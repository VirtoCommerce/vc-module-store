using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.Platform.Security.Authorization;
using VirtoCommerce.StoreModule.Core.Security;

namespace VirtoCommerce.StoreModule.Web.Authorization;

public sealed class StoreLoginOnBehalfAuthorizationHandler(IOptions<MvcNewtonsoftJsonOptions> jsonOptions)
    : AuthorizationHandler<LoginOnBehalfRequirement, ApplicationUser>
{
    private readonly JsonSerializerSettings _jsonSettings = jsonOptions.Value.SerializerSettings;

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, LoginOnBehalfRequirement requirement, ApplicationUser resource)
    {
        if (resource.StoreId.IsNullOrEmpty() || !IsCustomer(resource))
        {
            return Task.CompletedTask;
        }

        var allowedStoreIds = context.User
            .FindPermissions(requirement.Permission, _jsonSettings)
            .SelectMany(x => x.AssignedScopes)
            .OfType<StoreSelectedScope>()
            .Select(x => x.StoreId);

        if (allowedStoreIds.ContainsIgnoreCase(resource.StoreId))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }

    // CustomUserClaimsPrincipalFactory treats an empty user type as Customer.
    private static bool IsCustomer(ApplicationUser user)
    {
        return user.UserType.IsNullOrEmpty() || user.UserType.EqualsIgnoreCase(nameof(UserType.Customer));
    }
}
