using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Model.Search;
using VirtoCommerce.StoreModule.Core.Services;

namespace VirtoCommerce.StoreModule.Data.ExportImport
{
    public sealed class StoreExportImport
    {
        private readonly IStoreService _storeService;
        private readonly IStoreSearchService _storeSearchService;
        private readonly JsonSerializer _jsonSerializer;
        private const int _batchSize = 50;

        public StoreExportImport(IStoreService storeService, IStoreSearchService storeSearchService, JsonSerializer jsonSerializer)
        {
            _storeService = storeService;
            _jsonSerializer = jsonSerializer;
            _storeSearchService = storeSearchService;
        }

        public async Task DoExportAsync(Stream outStream, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var progressInfo = new ExportImportProgressInfo { Description = "The store are loading" };
            progressCallback(progressInfo);

            using var sw = new StreamWriter(outStream);
            using var writer = new JsonTextWriter(sw);
            await writer.WriteStartObjectAsync(cancellationToken);

            progressInfo.Description = "Stores are started to export";
            progressCallback(progressInfo);

            await writer.WritePropertyNameAsync("Stores", cancellationToken);
            await writer.SerializeArrayWithPagingAsync(_jsonSerializer, _batchSize, async (skip, take) =>
            {
                var searchCriteria = AbstractTypeFactory<StoreSearchCriteria>.TryCreateInstance();
                searchCriteria.Take = take;
                searchCriteria.Skip = skip;

                var searchResult = await _storeSearchService.SearchNoCloneAsync(searchCriteria);
                return (GenericSearchResult<Store>)searchResult;
            }, (processedCount, totalCount) =>
            {
                progressInfo.Description = $"{processedCount} of {totalCount} stores have been exported";
                progressCallback(progressInfo);
            }, cancellationToken);

            await writer.WriteEndObjectAsync(cancellationToken);
            await writer.FlushAsync(cancellationToken);
        }

        public async Task DoImportAsync(Stream inputStream, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var progressInfo = new ExportImportProgressInfo();

            using var streamReader = new StreamReader(inputStream);
            using var reader = new JsonTextReader(streamReader);
            while (await reader.ReadAsync(cancellationToken))
            {
                if (reader.TokenType == JsonToken.PropertyName)
                {
                    if (reader.Value.ToString() == "Stores")
                    {
                        await reader.DeserializeArrayWithPagingAsync<Store>(_jsonSerializer, _batchSize, items => SaveStoresAsync(items, progressInfo, cancellationToken), processedCount =>
                        {
                            progressInfo.Description = $"{processedCount} stores have been imported";
                            progressCallback(progressInfo);
                        }, cancellationToken);
                    }
                }
            }
        }

        /// <summary>
        /// A store can be refused, e.g. because a setting needs something this environment does not have. Then the stores
        /// of the batch are saved one by one, so only the refused ones are skipped, and the log names them with the reason.
        /// </summary>
        private async Task SaveStoresAsync(IList<Store> stores, ExportImportProgressInfo progressInfo, CancellationToken cancellationToken)
        {
            try
            {
                await _storeService.SaveChangesAsync(stores);
            }
            catch (PlatformException)
            {
                foreach (var store in stores)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        await _storeService.SaveChangesAsync([store]);
                    }
                    catch (PlatformException ex)
                    {
                        progressInfo.Errors.Add($"The store \"{store.Id}\" has not been imported: {ex.Message}");
                    }
                }
            }
        }
    }
}
