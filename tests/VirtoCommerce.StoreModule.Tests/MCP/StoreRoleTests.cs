using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.MCP.Core.Models;
using VirtoCommerce.MCP.Testing;
using VirtoCommerce.StoreModule.Tests.MCP.StoreSetup;
using Xunit;
using static VirtoCommerce.StoreModule.Tests.MCP.StoreToolsTestContext;

namespace VirtoCommerce.StoreModule.Tests.MCP;

// The store administrator's role, as the README writes it down, covers the parts Pricing, Inventory and Catalog's filters
// add to a store's setup. Each stand-in names the permissions of the part it stands for.
public class StoreRoleTests
{
    [Fact]
    public async Task GetStoreReadinessReport_UserWithTheRolePermissions_ReadsThePricingInventoryAndFilteringFindings()
    {
        //Arrange
        await using var harness = CreateHarness(
            new TestCheckPart("pricing") { Permissions = new McpSetupPermissions { Read = "pricing:read" } }
                .WithFinding("pricing-no-price-list", McpFindingSeverities.Critical),
            new TestCheckPart("inventory") { Permissions = new McpSetupPermissions { Read = "inventory:fulfillment:read" } }
                .WithFinding("inventory-no-fulfillment-center", McpFindingSeverities.Critical),
            new TestCheckPart("filtering") { Permissions = FilteringPermissions() }
                .WithFinding("filtering-unknown-property", McpFindingSeverities.Warning));

        //Act
        var result = await CallAsync(harness, StoreAdministrator(), "get_store_readiness_report", new { store_id = StoreA });

        //Assert
        var json = result.EnsureSucceeded().Json;
        Assert.Empty(json.GetProperty("not_shown").EnumerateArray());
        Assert.Equal(["filtering-unknown-property", "inventory-no-fulfillment-center", "pricing-no-price-list"],
            json.GetProperty("findings").EnumerateArray().Select(x => x.GetProperty("id").GetString()).Order());
    }

    [Fact]
    public async Task ApplyStoreSetup_UserWithTheRolePermissions_ChangesTheStoresFilters()
    {
        //Arrange
        var filtering = new TestApplyPart("filtering") { Permissions = FilteringPermissions() };
        await using var harness = CreateHarness(filtering);
        var setup = new Dictionary<string, object> { ["filtering"] = new { methods = new[] { "Brand" } } };

        //Act
        var result = await CallAsync(harness, StoreAdministrator(), "apply_store_setup", new { store_id = StoreA, setup }, approved: true);

        //Assert
        result.EnsureSucceeded();
        Assert.Equal(["Brand"], filtering.Saved[StoreA]);
    }

    private static McpSetupPermissions FilteringPermissions()
    {
        return new McpSetupPermissions { Read = "catalog:BrowseFilters:Read", Update = "catalog:BrowseFilters:Update", Create = "catalog:BrowseFilters:Update" };
    }
}
