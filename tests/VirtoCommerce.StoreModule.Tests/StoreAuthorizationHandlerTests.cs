using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.JsonConverters;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Security;
using VirtoCommerce.StoreModule.Data.Authorization;
using VirtoCommerce.StoreModule.Web.Authorization;
using Xunit;
using static VirtoCommerce.StoreModule.Core.ModuleConstants.Security.Permissions;

namespace VirtoCommerce.StoreModule.Tests;

public class StoreAuthorizationHandlerTests
{
    private const string _authenticationType = "test";
    private readonly MvcNewtonsoftJsonOptions _jsonOptions = new();

    public StoreAuthorizationHandlerTests()
    {
        AbstractTypeFactory<PermissionScope>.RegisterType<StoreSelectedScope>();
        _jsonOptions.SerializerSettings.Converters.Add(new PolymorphJsonConverter());
    }

    [Theory]
    [InlineData(null, null, Read, "store1", true)]
    [InlineData(null, "store1", Read, "store1", true)]
    [InlineData("store1", null, Read, "store1", true)]
    [InlineData("store1", "store2", Read, "store1", true)]
    [InlineData("store2", "store1", Read, "store1", true)]
    [InlineData("store2", "store3", Read, "store1", false)]
    public async Task HandleAsync_UserHasStoreScope_SucceedsForThatStore(string scope1, string scope2, string permission, string storeId, bool expectedHasSucceeded)
    {
        // Arrange
        Claim[] userClaims =
        [
            PermissionClaim(permission, scope1),
            PermissionClaim(permission, scope2),
        ];

        var userPrincipal = new ClaimsPrincipal(new ClaimsIdentity(userClaims, _authenticationType));
        var store = new Store { Id = storeId };
        var context = new AuthorizationHandlerContext([new StoreAuthorizationRequirement(permission)], userPrincipal, store);
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(context);

        // Assert
        Assert.Equal(expectedHasSucceeded, context.HasSucceeded);
    }


    private Claim PermissionClaim(string permissionName, string scope)
    {
        var permission = new Permission { Name = permissionName };

        if (scope != null)
        {
            permission.AssignedScopes.Add(new StoreSelectedScope { Scope = scope });
        }

        return permission.ToClaim(_jsonOptions.SerializerSettings);
    }

    private StoreAuthorizationHandler CreateHandler()
    {
        return new StoreAuthorizationHandler(Options.Create(_jsonOptions));
    }
}
