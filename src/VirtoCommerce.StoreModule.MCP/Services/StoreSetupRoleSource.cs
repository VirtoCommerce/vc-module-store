using System.Collections.Generic;
using System.Linq;
using VirtoCommerce.MCP.Core.Roles;
using VirtoCommerce.StoreModule.Core.MCP;
using VirtoCommerce.StoreModule.Core.MCP.StoreSetup;

namespace VirtoCommerce.StoreModule.MCP.Services;

// The permissions of every part of a store's setup, added to the store administrator's role: a module that plugs a part in
// gives the role the part's permissions as it adds the part, and Store references none of them. A part names no module, so
// each permission belongs to the module that registered it.
public class StoreSetupRoleSource(IStoreSetupService setupService) : IMcpRoleSource
{
    public virtual IEnumerable<McpRoleAddition> GetAdditions()
    {
        return setupService.GetParts().Select(part => new McpRoleAddition
        {
            RoleId = StoreAdministratorRole.Id,
            Permissions = (part.Permissions?.GetPermissionNames() ?? [])
                .Select(name => new McpRolePermission { Name = name, Reason = $"{part.Title}: a part of a store's setup." })
                .ToList(),
        });
    }
}
