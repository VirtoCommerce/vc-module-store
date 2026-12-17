using Microsoft.Extensions.DependencyInjection;
using VirtoCommerce.MCP.Core.Extensions;
using VirtoCommerce.StoreModule.MCP.Roles;
using VirtoCommerce.StoreModule.MCP.Services;

namespace VirtoCommerce.StoreModule.MCP;

public static class StoreMcpServiceCollectionExtensions
{
    // The services the store admin tools use, and the store administrator's role for the MCP module's Agent setup. The
    // tools themselves are added by AddMcpCapabilities.
    public static IServiceCollection AddStoreMcpServices(this IServiceCollection services)
    {
        services.AddTransient<StoreAccess>();
        services.AddTransient<StoreBackOfficeLinks>();
        services.AddTransient<StoreFindingRows>();
        services.AddTransient<StoreSetupLeftovers>();

        services.AddMcpRole(StoreAdministratorRoleDeclaration.Create());
        services.AddMcpRoleSource<StoreSetupRoleSource>();

        return services;
    }
}
