using FluentAssertions;
using VirtoCommerce.StoreModule.Core.Model;
using VirtoCommerce.StoreModule.Data.Services.Validation;
using Xunit;

namespace VirtoCommerce.StoreModule.Tests
{
    public class StoreValidatorTests
    {
        private readonly StoreValidator _validator = new();

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("http://localhost:3000")]
        [InlineData("https://store.example.com/")]
        [InlineData("HTTPS://store.example.com/b2b")]
        public void Validate_WebUrl_IsValid(string url)
        {
            var store = new Store { Id = "store", Url = url, SecureUrl = url };

            _validator.Validate(store).IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("javascript:alert(1)")]
        [InlineData("javascript://%0aalert(1)")]
        [InlineData("JavaScript:alert(1)")]
        [InlineData("data:text/html,<script>alert(1)</script>")]
        [InlineData("vbscript:msgbox(1)")]
        [InlineData("ftp://store.example.com")]
        [InlineData("store.example.com")]
        [InlineData("/relative/path")]
        public void Validate_NotWebUrl_IsInvalid(string url)
        {
            _validator.Validate(new Store { Id = "store", Url = url }).IsValid.Should().BeFalse();
            _validator.Validate(new Store { Id = "store", SecureUrl = url }).IsValid.Should().BeFalse();
        }
    }
}
