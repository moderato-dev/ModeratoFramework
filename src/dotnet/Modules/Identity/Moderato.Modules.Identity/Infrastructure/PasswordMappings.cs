using Microsoft.AspNetCore.Identity;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Infrastructure;

internal static class PasswordMappings
{
    public static OwnPasswordRules ToRules(this PasswordOptions options) => new()
    {
        MinLength = options.RequiredLength,
        MinUniqueCharacters = options.RequiredUniqueChars,
        IsDigitRequired = options.RequireDigit,
        IsLowercaseRequired = options.RequireLowercase,
        IsUppercaseRequired = options.RequireUppercase,
        IsSymbolRequired = options.RequireNonAlphanumeric,
    };

    public static NewPasswordRefusedError ToNewPasswordRefused(this IdentityResult result) =>
        new(string.Join(' ', result.Errors.Select(error => error.Description)))
        {
            Rules = [.. result.Errors.Select(error => error.Code)],
        };
}
