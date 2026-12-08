using System;
using FluentValidation;
using VirtoCommerce.StoreModule.Core.Model;

namespace VirtoCommerce.StoreModule.Data.Services.Validation
{
    public class StoreValidator : AbstractValidator<Store>
    {
        public StoreValidator()
        {
            RuleFor(store => store.Id).NotEmpty().Matches(@"^[a-zA-Z0-9_\-]*$");
            // Store URLs are opened in the back office and used in links sent to customers
            RuleFor(store => store.Url).Must(BeEmptyOrWebUrl).WithMessage("'{PropertyName}' must be an absolute http or https URL.");
            RuleFor(store => store.SecureUrl).Must(BeEmptyOrWebUrl).WithMessage("'{PropertyName}' must be an absolute http or https URL.");
        }

        private static bool BeEmptyOrWebUrl(string url)
        {
            return string.IsNullOrEmpty(url) ||
                   Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }
    }
}
