using VirtoCommerce.MCP.Core.Roles;
using VirtoCommerce.Platform.Core;
using VirtoCommerce.StoreModule.Core;
using VirtoCommerce.StoreModule.Core.MCP;

namespace VirtoCommerce.StoreModule.MCP.Roles;

// The role of a store administrator who works through an AI agent, for the MCP module's Agent setup. Store declares its
// own permissions here. The modules that plug a part into a store's setup add the part's permissions through the setup
// (StoreSetupRoleSource), so on a platform the role holds the permissions of the installed modules only.
public static class StoreAdministratorRoleDeclaration
{
    public static McpRole Create()
    {
        return new McpRole
        {
            Id = StoreAdministratorRole.Id,
            ModuleId = ModuleConstants.ModuleId,
            Name = "Store administrator (AI agents)",
            Description = "Sets stores up and runs them through an AI agent: creates a configured store, checks whether a store is ready to open, " +
                "changes its setup and settings, and opens or closes it.",
            Permissions =
            [
                Permission(ModuleConstants.Security.Permissions.Access, "The Stores screen that the agent's answers link to."),
                Permission(ModuleConstants.Security.Permissions.Read, "The tools that read stores: the list, the overview, the setup options, the settings and the readiness report."),
                Permission(ModuleConstants.Security.Permissions.Create, "create_configured_store, which creates a store with its whole setup."),
                Permission(ModuleConstants.Security.Permissions.Update, "The tools that change a store's setup and settings, and open or close it."),
                Permission(PlatformConstants.Security.Permissions.SettingQuery, "The MCP module's search_settings and explain_setting, which explain the platform's settings."),
                Permission(VirtoCommerce.MCP.Core.ModuleConstants.Security.Permissions.AuditRead, "The Agent audit log: what the agent did, and why it was refused."),
            ],
        };
    }

    private static McpRolePermission Permission(string name, string reason)
    {
        return new McpRolePermission { Name = name, Reason = reason };
    }
}
