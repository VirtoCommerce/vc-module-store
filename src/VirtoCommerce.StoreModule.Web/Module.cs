using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VirtoCommerce.MCP.Core.Extensions;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.DynamicProperties;
using VirtoCommerce.Platform.Core.Events;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.Platform.Core.Jobs;
using VirtoCommerce.Platform.Core.Modularity;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Core.Security.Events;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.Platform.Data.Extensions;
using VirtoCommerce.Platform.Data.MySql.Extensions;
using VirtoCommerce.Platform.Data.PostgreSql.Extensions;
using VirtoCommerce.Platform.Data.SqlServer.Extensions;
using VirtoCommerce.StoreModule.Core;
using VirtoCommerce.StoreModule.Core.Events;
using VirtoCommerce.StoreModule.Core.Extensions;
using VirtoCommerce.StoreModule.Core.MCP.StoreSetup;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Notifications;
using VirtoCommerce.StoreModule.Core.Security;
using VirtoCommerce.StoreModule.Core.Services;
using VirtoCommerce.StoreModule.Data.ExportImport;
using VirtoCommerce.StoreModule.Data.Handlers;
using VirtoCommerce.StoreModule.Data.Jobs;
using VirtoCommerce.StoreModule.Data.MCP.StoreSetup;
using VirtoCommerce.StoreModule.Data.MySql;
using VirtoCommerce.StoreModule.Data.PostgreSql;
using VirtoCommerce.StoreModule.Data.Repositories;
using VirtoCommerce.StoreModule.Data.Services;
using VirtoCommerce.StoreModule.Data.SqlServer;
using VirtoCommerce.StoreModule.MCP;
using VirtoCommerce.StoreModule.Web.Authorization;
using static VirtoCommerce.Platform.Core.PlatformConstants.Security.Permissions;

using ISeoResolver = VirtoCommerce.Seo.Core.Services.ISeoResolver;

namespace VirtoCommerce.StoreModule.Web
{
    public class Module : IModule, IExportSupport, IImportSupport, IHasConfiguration, IHasModuleService
    {
        // The MCP module is an optional dependency: when it is installed, it initializes before this module. Its contracts
        // (VirtoCommerce.MCP.Core and the MCP SDK) are packaged with this module (module.keep), so they load without it.
        private const string McpModuleId = "VirtoCommerce.MCP";

        public ManifestModuleInfo ModuleInfo { get; set; }

        public IModuleService ModuleService { get; set; }
        private IApplicationBuilder _appBuilder;
        public IConfiguration Configuration { get; set; }

        public void Initialize(IServiceCollection serviceCollection)
        {
            serviceCollection.AddDbContext<StoreDbContext>(options =>
            {
                var databaseProvider = Configuration.GetValue("DatabaseProvider", "SqlServer");
                var connectionString = Configuration.GetConnectionString(ModuleInfo.Id) ?? Configuration.GetConnectionString("VirtoCommerce");

                switch (databaseProvider)
                {
                    case "MySql":
                        options.UseMySqlDatabase(connectionString, typeof(MySqlDataAssemblyMarker), Configuration);
                        break;
                    case "PostgreSql":
                        options.UsePostgreSqlDatabase(connectionString, typeof(PostgreSqlDataAssemblyMarker), Configuration);
                        break;
                    default:
                        options.UseSqlServerDatabase(connectionString, typeof(SqlServerDataAssemblyMarker), Configuration);
                        break;
                }
            });

            serviceCollection.AddTransient<LogChangesChangedEventHandler>();
            serviceCollection.AddTransient<SendStoreUserVerificationEmailHandler>();

            // Neither is triggerable by name. The change-log job writes audit rows, and an OperationLog whose Id matches
            // an existing row takes ChangeLogService.SaveChangesAsync's Patch branch; the verification job would let a
            // caller-supplied payload send a store-branded email to any address.
            serviceCollection.AddBackgroundJob<LogEntityChangesJobHandler, LogEntityChangesJobPayload>(triggerable: false);
            serviceCollection.AddBackgroundJob<SendUserEmailVerificationJobHandler, SendUserEmailVerificationJobPayload>(triggerable: false);
            serviceCollection.AddTransient<IStoreNotificationSender, StoreNotificationSender>();
            serviceCollection.AddTransient<IStoreRepository, StoreRepository>();
            serviceCollection.AddTransient<Func<IStoreRepository>>(provider => () => provider.CreateScope().ServiceProvider.GetService<IStoreRepository>());
            serviceCollection.AddTransient<IStoreService, StoreService>();
            serviceCollection.AddTransient<IStoreSearchService, StoreSearchService>();
            serviceCollection.AddTransient<StoreExportImport>();
            serviceCollection.AddTransient<ISeoResolver, StoreSeoResolver>();
            serviceCollection.AddTransient<IAuthorizationHandler, StoreAuthorizationHandler>();
            serviceCollection.AddTransient<IAuthorizationHandler, StoreLoginOnBehalfAuthorizationHandler>();
            serviceCollection.AddTransient<IStoreCurrencyResolver, StoreCurrencyResolver>();
            serviceCollection.AddTransient<IPublicStoreSettings, PublicStoreSettings>();
            serviceCollection.AddTransient<IStoreAuthenticationService, StoreAuthenticationService>();
            serviceCollection.AddTransient<IStoreAuthenticationSchemeService, StoreAuthenticationSchemeService>();
            serviceCollection.AddTransient<IStoreAuthenticationSchemeSearchService, StoreAuthenticationSchemeSearchService>();

            serviceCollection.AddOptions<StoreAssetsOptions>().Bind(Configuration.GetSection(StoreAssetsOptions.SectionName));
            serviceCollection.AddSingleton<IStoreAssetPublicUrlResolver, StoreAssetPublicUrlResolver>();

            // A store's setup: Store's own parts here; other modules add theirs with AddStoreSetupPart.
            serviceCollection.AddTransient<IStoreSetupService, StoreSetupService>();
            serviceCollection.AddTransient<IStoreSetupSettings, StoreSetupSettings>();
            serviceCollection.AddTransient<IStoreSetupFindings, StoreSetupFindings>();
            // The MCP module's setting rules, which StoreSetupSettings uses with the MCP module installed or not.
            serviceCollection.AddMcpSettingRules();
            serviceCollection.AddStoreSetupPart<StoreBasicsSetupPart>();
            serviceCollection.AddStoreSetupPart<StoreSettingsSetupPart>();

            if (ModuleService.IsInstalled(McpModuleId))
            {
                // The store admin toolset, in the MCP module's admin scope.
                serviceCollection.AddStoreMcpServices();
                serviceCollection.AddMcpCapabilities<McpAssemblyMarker>();
            }
        }

        public void PostInitialize(IApplicationBuilder appBuilder)
        {
            _appBuilder = appBuilder;

            var dynamicPropertyRegistrar = appBuilder.ApplicationServices.GetRequiredService<IDynamicPropertyRegistrar>();
            dynamicPropertyRegistrar.RegisterType<Store>();

            var settingsRegistrar = appBuilder.ApplicationServices.GetRequiredService<ISettingsRegistrar>();
            settingsRegistrar.RegisterSettings(ModuleConstants.Settings.AllSettings, ModuleInfo.Id);
            // Register settings for type Store
            settingsRegistrar.RegisterSettingsForType(ModuleConstants.Settings.AllSettings, nameof(Store));

            var permissionsRegistrar = appBuilder.ApplicationServices.GetRequiredService<IPermissionsRegistrar>();
            permissionsRegistrar.RegisterPermissions(ModuleInfo.Id, "Store", ModuleConstants.Security.Permissions.AllPermissions);

            // Register permission scopes
            AbstractTypeFactory<PermissionScope>.RegisterType<StoreSelectedScope>();

            permissionsRegistrar.WithAvailabeScopesForPermissions(
                [
                    SecurityLoginOnBehalf,
                    ModuleConstants.Security.Permissions.Read,
                    ModuleConstants.Security.Permissions.Update,
                    ModuleConstants.Security.Permissions.Delete,
                ],
                new StoreSelectedScope());

            // Register event handlers
            appBuilder.RegisterEventHandler<StoreChangedEvent, LogChangesChangedEventHandler>();
            appBuilder.RegisterEventHandler<UserVerificationEmailEvent, SendStoreUserVerificationEmailHandler>();

            var databaseProvider = Configuration.GetValue("DatabaseProvider", "SqlServer");

            using (var serviceScope = appBuilder.ApplicationServices.CreateScope())
            {
                var dbContext = serviceScope.ServiceProvider.GetRequiredService<StoreDbContext>();

                if (databaseProvider == "SqlServer")
                {
                    dbContext.Database.MigrateIfNotApplied(MigrationName.GetUpdateV2MigrationName(ModuleInfo.Id));
                }

                dbContext.Database.Migrate();
            }

            var registrar = appBuilder.ApplicationServices.GetService<INotificationRegistrar>();
            registrar.RegisterNotification<StoreDynamicEmailNotification>();
        }

        public void Uninstall()
        {
            //Nothing do here
        }

        public Task ExportAsync(Stream outStream, ExportImportOptions options, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
        {
            return _appBuilder.ApplicationServices.GetRequiredService<StoreExportImport>().DoExportAsync(outStream, progressCallback, cancellationToken);
        }

        public Task ImportAsync(Stream inputStream, ExportImportOptions options, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
        {
            return _appBuilder.ApplicationServices.GetRequiredService<StoreExportImport>().DoImportAsync(inputStream, progressCallback, cancellationToken);
        }
    }
}
