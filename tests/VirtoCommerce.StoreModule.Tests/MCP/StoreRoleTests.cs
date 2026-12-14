using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using VirtoCommerce.MCP.Core.Models;
using VirtoCommerce.MCP.Testing;
using VirtoCommerce.StoreModule.Core.MCP;
using VirtoCommerce.StoreModule.MCP.Roles;
using VirtoCommerce.StoreModule.Tests.MCP.StoreSetup;
using Xunit;
using static VirtoCommerce.StoreModule.Tests.MCP.StoreToolsTestContext;

namespace VirtoCommerce.StoreModule.Tests.MCP;

// The store administrator's role, assembled from Store's declaration and the parts of a store's setup, covers the parts
// Payment, Pricing, Inventory and Catalog's filters add. Each stand-in names the permissions of the part it stands for:
// Payment's own since Payment 3.1016.0.
public class StoreRoleTests
{
    // The README heading whose json block lists the permissions Store declares.
    private const string ReadmeRoleHeading = "### The role";

    [Fact]
    public async Task TheRole_HoldsStoresDeclaration_AndThePermissionsOfEveryPartOfTheSetup()
    {
        //Arrange
        await using var harness = CreateHarness(new TestCheckPart("payment") { Permissions = PaymentPermissions() });

        //Act
        var permissions = harness.GetRolePermissions(StoreAdministratorRole.Id);

        //Assert: Store's own parts, basics and settings, and the catalog part's stand-in name store permissions Store declares too
        Assert.Equal(
            ["store:access", "store:read", "store:create", "store:update", "platform:setting:read", "mcp:audit:read", "payment:read", "payment:update"],
            permissions);
    }

    // A module that is not installed registers no part, so its permissions are not in the role.
    [Fact]
    public async Task TheRole_LacksThePermissionsOfAPart_WhoseModuleIsNotInstalled()
    {
        //Arrange
        await using var harness = CreateHarness();

        //Act
        var permissions = harness.GetRolePermissions(StoreAdministratorRole.Id);

        //Assert
        Assert.Equal(StoreAdministratorRoleDeclaration.Create().Permissions.Select(x => x.Name), permissions);
    }

    // The README writes down exactly what Store declares, so it cannot fall behind the code.
    [Fact]
    public void TheReadme_ListsThePermissionsStoreDeclares()
    {
        //Arrange
        var declared = StoreAdministratorRoleDeclaration.Create().Permissions.Select(x => x.Name).ToList();

        //Act
        var written = ReadReadmeJsonBlock(ReadmeRoleHeading);

        //Assert
        var notDeclared = written.Except(declared, StringComparer.OrdinalIgnoreCase).ToList();
        var notWritten = declared.Except(written, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.True(notDeclared.Count == 0 && notWritten.Count == 0,
            $"README.md, '{ReadmeRoleHeading}': lists [{string.Join(", ", notDeclared)}] that Store does not declare, and lacks [{string.Join(", ", notWritten)}] that it declares.");
    }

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
        var result = await CallAsync(harness, StoreAdministrator(harness), "get_store_readiness_report", new { store_id = StoreA });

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
        var result = await CallAsync(harness, StoreAdministrator(harness), "apply_store_setup", new { store_id = StoreA, setup }, approved: true);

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
        var result = await CallAsync(harness, StoreAdministrator(harness), "apply_store_setup", new { store_id = StoreA, setup }, approved: true);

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

    // The json block that follows the heading in the repository's README.md.
    private static List<string> ReadReadmeJsonBlock(string heading)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "VirtoCommerce.StoreModule.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        var lines = File.ReadAllLines(Path.Combine(directory.FullName, "README.md"));
        var start = Array.FindIndex(lines, x => x.Trim() == heading);
        Assert.True(start >= 0, $"README.md has no '{heading}'.");
        var open = Array.FindIndex(lines, start + 1, x => x.Trim() == "```json");
        var close = open < 0 ? -1 : Array.FindIndex(lines, open + 1, x => x.Trim() == "```");
        Assert.True(open > start && close > open, $"README.md has no json block after '{heading}'.");

        return JsonSerializer.Deserialize<List<string>>(string.Join(Environment.NewLine, lines[(open + 1)..close]));
    }
}
