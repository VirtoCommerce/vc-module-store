using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Moq;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.Exceptions;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;
using VirtoCommerce.StoreModule.Data.ExportImport;
using Xunit;

namespace VirtoCommerce.StoreModule.Tests.ExportImport;

public class StoreImportRefusalTests
{
    private readonly Mock<IStoreService> _storeService = new();
    private readonly List<string> _saved = [];

    [Fact]
    public async Task ARefusedStore_IsReported_AndTheOthersAreImported()
    {
        _storeService.Setup(x => x.SaveChangesAsync(It.IsAny<IList<Store>>())).Returns((IList<Store> stores) =>
        {
            if (stores.Any(x => x.Id == "refused"))
            {
                throw new PlatformException("No secret key");
            }

            _saved.AddRange(stores.Select(x => x.Id));
            return Task.CompletedTask;
        });

        var progress = await ImportAsync();

        Assert.Equal(["first", "last"], _saved);
        Assert.Equal("The store \"refused\" has not been imported: No secret key", Assert.Single(progress.Errors));
    }

    [Fact]
    public async Task AnyOtherFailure_StopsTheImport()
    {
        _storeService.Setup(x => x.SaveChangesAsync(It.IsAny<IList<Store>>())).ThrowsAsync(new InvalidOperationException("The database is down"));

        await Assert.ThrowsAsync<InvalidOperationException>(ImportAsync);
    }

    private async Task<ExportImportProgressInfo> ImportAsync()
    {
        const string json = """{ "Stores": [{ "Id": "first" }, { "Id": "refused" }, { "Id": "last" }] }""";
        ExportImportProgressInfo progress = null;

        await new StoreExportImport(_storeService.Object, Mock.Of<IStoreSearchService>(), JsonSerializer.CreateDefault())
            .DoImportAsync(new MemoryStream(Encoding.UTF8.GetBytes(json)), x => progress = x, TestContext.Current.CancellationToken);

        return progress;
    }
}
