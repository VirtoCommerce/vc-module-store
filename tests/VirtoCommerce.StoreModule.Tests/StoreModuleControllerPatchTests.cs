using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.JsonPatch;
using Microsoft.AspNetCore.JsonPatch.Operations;
using Microsoft.AspNetCore.Mvc;
using Moq;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Core.Services;
using VirtoCommerce.StoreModule.Web.Controllers.Api;
using Xunit;

namespace VirtoCommerce.StoreModule.Tests
{
    public class StoreModuleControllerPatchTests
    {
        private const string ScopedStoreId = "A";
        private const string OtherStoreId = "B";

        private readonly Mock<IStoreService> _storeService = new();
        private readonly Mock<IAuthorizationService> _authorizationService = new();
        private readonly Dictionary<string, Store> _stores = new()
        {
            [ScopedStoreId] = new Store { Id = ScopedStoreId, Name = "Store A", Url = "https://a.example" },
            [OtherStoreId] = new Store { Id = OtherStoreId, Name = "Store B", Url = "https://b.example" },
        };

        public StoreModuleControllerPatchTests()
        {
            _storeService
                .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync((IList<string> ids, string _, bool _) =>
                    ids.Where(_stores.ContainsKey).Select(id => _stores[id]).ToList());

            // The user holds store:update scoped to store A only
            _authorizationService
                .Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object>(), It.IsAny<IEnumerable<IAuthorizationRequirement>>()))
                .ReturnsAsync((ClaimsPrincipal _, object resource, IEnumerable<IAuthorizationRequirement> _) =>
                    resource is Store store && store.Id == ScopedStoreId
                        ? AuthorizationResult.Success()
                        : AuthorizationResult.Failed());
        }

        [Fact]
        public async Task PatchStore_ChangesOtherFields_Saves()
        {
            var patch = new JsonPatchDocument<Store>();
            patch.Replace(x => x.Name, "Renamed");

            var result = await CreateController().PatchStore(ScopedStoreId, patch);

            result.Should().BeOfType<NoContentResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.Is<IList<Store>>(s => s.Single().Id == ScopedStoreId && s.Single().Name == "Renamed")), Times.Once);
        }

        [Theory]
        [InlineData(OtherStoreId)]   // existing store outside the user's scope
        [InlineData("NEWSTORE")]     // non-existent store: would be created without store:create
        [InlineData("a")]            // same store, different case
        public async Task PatchStore_ChangesId_IsRejectedAndNothingSaved(string newId)
        {
            var patch = new JsonPatchDocument<Store>();
            patch.Replace(x => x.Id, newId);
            patch.Replace(x => x.Url, "https://attacker.example");
            // As in the reported exploit: nulling child collections keeps store A's child rows out of the save
            patch.Operations.Add(new Operation<Store>("replace", "/seoInfos", from: null, value: null));
            patch.Operations.Add(new Operation<Store>("replace", "/dynamicProperties", from: null, value: null));

            var result = await CreateController().PatchStore(ScopedStoreId, patch);

            result.Should().BeOfType<BadRequestObjectResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<Store>>()), Times.Never);
        }

        [Fact]
        public async Task PatchStore_RemovesId_IsRejectedAndNothingSaved()
        {
            var patch = new JsonPatchDocument<Store>();
            patch.Remove(x => x.Id);

            var result = await CreateController().PatchStore(ScopedStoreId, patch);

            result.Should().BeOfType<BadRequestObjectResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<Store>>()), Times.Never);
        }

        [Fact]
        public async Task PatchStore_StoreOutsideScope_IsForbidden()
        {
            var patch = new JsonPatchDocument<Store>();
            patch.Replace(x => x.Name, "Renamed");

            var result = await CreateController().PatchStore(OtherStoreId, patch);

            result.Should().BeOfType<ForbidResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<Store>>()), Times.Never);
        }

        [Fact]
        public async Task PatchStore_PatchedStoreFailsAuthorization_IsForbidden()
        {
            // A scope rule that depends on the patched object: the user may update store A only while it is Open
            _authorizationService
                .Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object>(), It.IsAny<IEnumerable<IAuthorizationRequirement>>()))
                .ReturnsAsync((ClaimsPrincipal _, object resource, IEnumerable<IAuthorizationRequirement> _) =>
                    resource is Store store && store.Id == ScopedStoreId && store.StoreState == StoreState.Open
                        ? AuthorizationResult.Success()
                        : AuthorizationResult.Failed());

            var patch = new JsonPatchDocument<Store>();
            patch.Replace(x => x.StoreState, StoreState.Closed);

            var result = await CreateController().PatchStore(ScopedStoreId, patch);

            result.Should().BeOfType<ForbidResult>();
            _storeService.Verify(x => x.SaveChangesAsync(It.IsAny<IList<Store>>()), Times.Never);
        }

        private StoreModuleController CreateController()
        {
            return new StoreModuleController(
                _storeService.Object,
                storeSearchService: null,
                userManager: null,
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
