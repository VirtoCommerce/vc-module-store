using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.JsonConverters;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Security.Authorization;
using VirtoCommerce.StoreModule.Core.Security;
using VirtoCommerce.StoreModule.Web.Authorization;
using Xunit;
using static VirtoCommerce.Platform.Core.PlatformConstants.Security.Permissions;

namespace VirtoCommerce.StoreModule.Tests;

public class StoreLoginOnBehalfAuthorizationHandlerTests
{
    private const string _authenticationType = "test";
    private readonly MvcNewtonsoftJsonOptions _jsonOptions = new();

    public StoreLoginOnBehalfAuthorizationHandlerTests()
    {
        AbstractTypeFactory<PermissionScope>.RegisterType<StoreSelectedScope>();
        _jsonOptions.SerializerSettings.Converters.Add(new PolymorphJsonConverter());
    }

    [Theory]
    [InlineData(null, null, "test-store", false)]
    [InlineData("test-store", null, "test-store", true)]
    [InlineData(null, "test-store", "test-store", true)]
    [InlineData("test-store", "test-store", "test-store", true)]
    [InlineData("test-store", null, null, false)]
    [InlineData(null, "test-store", null, false)]
    [InlineData("test-store", "test-store", null, false)]
    [InlineData("test-store", null, "other-store", false)]
    public async Task HandleAsync_OperatorHasStoreScope_SucceedsForUserOfThatStore(string scope1, string scope2, string userStoreId, bool expectedHasSucceeded)
    {
        // Arrange
        Claim[] operatorClaims =
        [
            PermissionClaim(scope1),
            PermissionClaim(scope2),
        ];

        var operatorPrincipal = new ClaimsPrincipal(new ClaimsIdentity(operatorClaims, _authenticationType));
        var impersonatedUser = new ApplicationUser { Id = "user-1", StoreId = userStoreId, UserType = nameof(UserType.Customer) };
        var context = new AuthorizationHandlerContext([new LoginOnBehalfRequirement()], operatorPrincipal, impersonatedUser);
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(context);

        // Assert
        Assert.Equal(expectedHasSucceeded, context.HasSucceeded);
    }

    [Theory]
    [InlineData(nameof(UserType.Customer), false, true)]
    [InlineData(null, false, true)]
    [InlineData("", false, true)]
    [InlineData(nameof(UserType.Manager), false, false)]
    [InlineData(nameof(UserType.Administrator), false, false)]
    [InlineData(nameof(UserType.Customer), true, false)]
    [InlineData(null, true, false)]
    [InlineData("", true, false)]
    public async Task HandleAsync_UserOfAllowedStore_SucceedsOnlyForCustomer(string userType, bool isAdministrator, bool expectedHasSucceeded)
    {
        // Arrange
        const string storeId = "test-store";
        var operatorPrincipal = new ClaimsPrincipal(new ClaimsIdentity([PermissionClaim(storeId)], _authenticationType));
        var impersonatedUser = new ApplicationUser { Id = "user-1", StoreId = storeId, UserType = userType, IsAdministrator = isAdministrator };
        var context = new AuthorizationHandlerContext([new LoginOnBehalfRequirement()], operatorPrincipal, impersonatedUser);
        var handler = CreateHandler();

        // Act
        await handler.HandleAsync(context);

        // Assert
        Assert.Equal(expectedHasSucceeded, context.HasSucceeded);
    }

    private Claim PermissionClaim(string scope)
    {
        var permission = new Permission { Name = SecurityLoginOnBehalf };

        if (scope != null)
        {
            permission.AssignedScopes.Add(new StoreSelectedScope { Scope = scope });
        }

        return permission.ToClaim(_jsonOptions.SerializerSettings);
    }

    private StoreLoginOnBehalfAuthorizationHandler CreateHandler()
    {
        return new StoreLoginOnBehalfAuthorizationHandler(Options.Create(_jsonOptions));
    }
}
