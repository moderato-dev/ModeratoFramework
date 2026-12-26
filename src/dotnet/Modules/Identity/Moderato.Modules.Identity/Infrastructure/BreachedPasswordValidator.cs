using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Identity.Infrastructure;

// UserManager asks every validator wherever a password is set.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class BreachedPasswordValidator(
    BreachedPasswordsBuilder settings,
    IServiceProvider services
) : IPasswordValidator<IdentityModuleUser>
{
    public const string ErrorCode = "PasswordBreached";

    private static readonly IdentityError Breached = new()
    {
        Code = ErrorCode,
        Description = "This password is known from a data leak. Choose another one.",
    };

    public async Task<IdentityResult> ValidateAsync(
        UserManager<IdentityModuleUser> manager,
        IdentityModuleUser user,
        string? password)
    {
        if (string.IsNullOrEmpty(password))
            return IdentityResult.Success;

        if (settings.HasCommonPasswords && CommonPasswords.Contains(password))
            return IdentityResult.Failed(Breached);

        if (settings.HasHaveIBeenPwned && await services.GetRequiredService<HaveIBeenPwned>().ContainsAsync(password))
            return IdentityResult.Failed(Breached);

        return IdentityResult.Success;
    }
}
