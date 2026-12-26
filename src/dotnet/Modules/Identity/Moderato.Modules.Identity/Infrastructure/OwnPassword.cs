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
    OwnPasswordCheck check,
    UserManager<IdentityModuleUser> users,
    ISecurityEventRecorder events,
    IOptions<IdentityOptions> options,
    IServiceProvider services
) : IOwnPassword
{
    public OwnPasswordRules Rules => options.Value.Password.ToRules();

    public async Task<Result<ChangeOwnPasswordError>> ChangeAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var known = await check.CheckAsync(userId, currentPassword);
        if (known.IsFailure)
            return (ChangeOwnPasswordError)known.Error;

        var user = known.Value;

        if (newPassword == currentPassword)
            return (ChangeOwnPasswordError)new UnchangedPasswordError();

        var changed = await users.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!changed.Succeeded)
        {
            return (ChangeOwnPasswordError)changed.ToNewPasswordRefused();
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
