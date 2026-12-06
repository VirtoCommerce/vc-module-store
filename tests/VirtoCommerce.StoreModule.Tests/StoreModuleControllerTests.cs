using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using VirtoCommerce.Platform.Core.Security;
using VirtoCommerce.StoreModule.Core;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Model.Search;
using VirtoCommerce.StoreModule.Core.Services;
using VirtoCommerce.StoreModule.Data.Authorization;
using VirtoCommerce.StoreModule.Web.Controllers.Api;
using Xunit;

namespace VirtoCommerce.StoreModule.Tests
{
    public class StoreModuleControllerTests
    {
        private const string ScopedStoreId = "A";
        private const string OtherStoreId = "B";
        private const string UserId = "user1";

        private readonly Mock<IStoreService> _storeService = new();
        private readonly Mock<IAuthorizationService> _authorizationService = new();
        private readonly Mock<UserManager<ApplicationUser>> _userManager = new(Mock.Of<IUserStore<ApplicationUser>>(), null, null, null, null, null, null, null, null);
        private readonly Dictionary<string, Store> _stores = new()
        {
            [ScopedStoreId] = new Store { Id = ScopedStoreId, Name = "Store A" },
            [OtherStoreId] = new Store { Id = OtherStoreId, Name = "Store B" },
        };

        // Permissions the caller holds, each limited to the listed stores
        private readonly Dictionary<string, string[]> _callerPermissions = new();

        public StoreModuleControllerTests()
        {
            _storeService
                .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync((IList<string> ids, string _, bool _) =>
                    ids.Where(_stores.ContainsKey).Select(id => _stores[id]).ToList());

            _authorizationService
                .Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object>(), It.IsAny<IEnumerable<IAuthorizationRequirement>>()))
                .ReturnsAsync((ClaimsPrincipal _, object resource, IEnumerable<IAuthorizationRequirement> requirements) =>
                    IsAllowed(resource, (StoreAuthorizationRequirement)requirements.Single())
                        ? AuthorizationResult.Success()
                        : AuthorizationResult.Failed());

            _userManager
                .Setup(x => x.FindByIdAsync(UserId))
                .ReturnsAsync(new ApplicationUser { Id = UserId, StoreId = ScopedStoreId });
            _storeService
                .Setup(x => x.GetUserAllowedStoreIdsAsync(It.IsAny<ApplicationUser>()))
                .ReturnsAsync([ScopedStoreId, OtherStoreId]);
        }

        [Fact]
        public async Task CreateStore_NewId_Saves()
        {
            var store = new Store { Id = "NEW", Name = "New store" };

            var result = await CreateController().CreateStore(store);

            result.Result.Should().BeOfType<OkObjectResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.Is<IList<Store>>(s => s.Single() == store)), Times.Once);
        }

        [Fact]
        public async Task CreateStore_ExistingId_WithoutUpdatePermission_IsForbidden()
        {
            _callerPermissions[ModuleConstants.Security.Permissions.Update] = [ScopedStoreId];

            var result = await CreateController().CreateStore(new Store { Id = OtherStoreId, Name = "Overwritten" });

            result.Result.Should().BeOfType<ForbidResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<Store>>()), Times.Never);
        }

        [Fact]
        public async Task CreateStore_ExistingId_WithUpdatePermission_Saves()
        {
            _callerPermissions[ModuleConstants.Security.Permissions.Update] = [ScopedStoreId];

            var result = await CreateController().CreateStore(new Store { Id = ScopedStoreId, Name = "Renamed" });

            result.Result.Should().BeOfType<OkObjectResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<Store>>()), Times.Once);
        }

        [Fact]
        public async Task GetUserAllowedStores_WithoutReadPermission_IsForbidden()
        {
            var result = await CreateController().GetUserAllowedStores(UserId);

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task GetUserAllowedStores_WithoutReadPermission_UnknownUser_IsForbidden()
        {
            var result = await CreateController().GetUserAllowedStores("unknown");

            result.Result.Should().BeOfType<ForbidResult>();
        }

        [Fact]
        public async Task GetUserAllowedStores_ScopedReader_GetsOnlyStoresInScope()
        {
            _callerPermissions[ModuleConstants.Security.Permissions.Read] = [ScopedStoreId];

            var result = await CreateController().GetUserAllowedStores(UserId);

            var stores = result.Result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeAssignableTo<IEnumerable<Store>>().Which;
            stores.Select(x => x.Id).Should().Equal(ScopedStoreId);
        }

        [Fact]
        public async Task GetUserAllowedStores_Reader_UnknownUser_ReturnsNotFound()
        {
            _callerPermissions[ModuleConstants.Security.Permissions.Read] = [ScopedStoreId, OtherStoreId];

            var result = await CreateController().GetUserAllowedStores("unknown");

            result.Result.Should().BeOfType<NotFoundResult>();
        }

        private bool IsAllowed(object resource, StoreAuthorizationRequirement requirement)
        {
            if (!_callerPermissions.TryGetValue(requirement.Permission, out var storeIds))
            {
                return false;
            }

            return resource switch
            {
                Store store => storeIds.Contains(store.Id),
                StoreSearchCriteria => true,
                _ => false,
            };
        }

        private StoreModuleController CreateController()
        {
            return new StoreModuleController(
                _storeService.Object,
                storeSearchService: null,
                _userManager.Object,
                notificationSearchService: null,
                notificationSender: null,
                signInManager: null,
                _authorizationService.Object,
                publicStoreSettings: null)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
            };
        }
    }
}
