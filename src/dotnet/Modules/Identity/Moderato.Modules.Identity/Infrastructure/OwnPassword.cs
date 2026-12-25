using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class OwnPassword(
    SignInManager<IdentityModuleUser> signIn,
    ISecurityEventRecorder events,
    IOptions<IdentityOptions> options,
    IServiceProvider services
) : IOwnPassword
{
    public OwnPasswordRules Rules
    {
        get
        {
            var rules = options.Value.Password;
            return new OwnPasswordRules
            {
                MinLength = rules.RequiredLength,
                MinUniqueCharacters = rules.RequiredUniqueChars,
                IsDigitRequired = rules.RequireDigit,
                IsLowercaseRequired = rules.RequireLowercase,
                IsUppercaseRequired = rules.RequireUppercase,
                IsSymbolRequired = rules.RequireNonAlphanumeric,
            };
        }
    }

    public async Task<Result<ChangeOwnPasswordError>> ChangeAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var users = signIn.UserManager;
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
            return (ChangeOwnPasswordError)new UserNotFoundError(userId);

        if (!await users.HasPasswordAsync(user))
            return (ChangeOwnPasswordError)new NoPasswordError();

        // Counts wrong passwords as the sign-in does: a session that was left open is no way to guess it.
        var check = await signIn.CheckPasswordSignInAsync(user, currentPassword, lockoutOnFailure: true);
        if (check.IsLockedOut)
            return (ChangeOwnPasswordError)new PasswordLockedOutError();

        if (!check.Succeeded)
            return (ChangeOwnPasswordError)new WrongPasswordError();

        if (newPassword == currentPassword)
            return (ChangeOwnPasswordError)new UnchangedPasswordError();

        var changed = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!changed.Succeeded)
        {
            return (ChangeOwnPasswordError)new NewPasswordRefusedError(
                string.Join(' ', changed.Errors.Select(error => error.Description)));
        }

        var id = userId.ToString(null, CultureInfo.InvariantCulture);
        await events.RecordAsync(
            new SecurityEvent(SecurityEventKeys.PasswordChanged)
            {
                AccountUserId = id,
                UserId = id,
                TenantId = services.GetService<ITenantContext>()?.TenantId?.Value,
            },
            cancellationToken);
        return new Success();
    }
}
