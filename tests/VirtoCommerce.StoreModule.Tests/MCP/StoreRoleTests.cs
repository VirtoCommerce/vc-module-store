using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VirtoCommerce.MCP.Core.Models;
using VirtoCommerce.MCP.Testing;
using VirtoCommerce.StoreModule.Tests.MCP.StoreSetup;
using Xunit;
using static VirtoCommerce.StoreModule.Tests.MCP.StoreToolsTestContext;

namespace VirtoCommerce.StoreModule.Tests.MCP;

// The store administrator's role, as the README writes it down, covers the parts Payment, Pricing, Inventory and Catalog's
// filters add to a store's setup. Each stand-in names the permissions of the part it stands for: Payment's own since
// Payment 3.1016.0.
public class StoreRoleTests
{
    [Fact]
    public async Task GetStoreReadinessReport_UserWithTheRolePermissions_ReadsThePaymentPricingInventoryAndFilteringFindings()
    {
        //Arrange
        await using var harness = CreateHarness(
            new TestCheckPart("payment") { Permissions = PaymentPermissions() }
                .WithFinding("payment-no-method", McpFindingSeverities.Critical),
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
        Assert.Equal(["filtering-unknown-property", "inventory-no-fulfillment-center", "payment-no-method", "pricing-no-price-list"],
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

    [Fact]
    public async Task ApplyStoreSetup_UserWithTheRolePermissions_ChangesTheStoresPaymentMethods()
    {
        //Arrange
        var payment = new TestApplyPart("payment") { Permissions = PaymentPermissions() };
        await using var harness = CreateHarness(payment);
        var setup = new Dictionary<string, object> { ["payment"] = new { methods = new[] { "DefaultManualPaymentMethod" } } };

        //Act
        var result = await CallAsync(harness, StoreAdministrator(), "apply_store_setup", new { store_id = StoreA, setup }, approved: true);

        //Assert
        result.EnsureSucceeded();
        Assert.Equal(["DefaultManualPaymentMethod"], payment.Saved[StoreA]);
    }

    // As Payment 3.1016.0 sets them: setting payment up on a new store creates its methods, which payment:update covers.
    private static McpSetupPermissions PaymentPermissions()
    {
        return new McpSetupPermissions { Read = "payment:read", Update = "payment:update", Create = "payment:update" };
    }

    private static McpSetupPermissions FilteringPermissions()
    {
        return new McpSetupPermissions { Read = "catalog:BrowseFilters:Read", Update = "catalog:BrowseFilters:Update", Create = "catalog:BrowseFilters:Update" };
    }
}
