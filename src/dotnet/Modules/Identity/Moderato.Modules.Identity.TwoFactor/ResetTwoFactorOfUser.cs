using System.Diagnostics.CodeAnalysis;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.TwoFactor;

// Who resets it takes a protection away: a person does it, never an AI client.
[OnlyInApp]
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ResetTwoFactorOfUser(
    SecondSteps steps,
    TwoFactorResets resets,
    UserGuard guard,
    ICurrentUser currentUser
)
{
    public async Task<Result<ResetTwoFactorError>> HandleAsync(AppUserId userId, CancellationToken cancellationToken)
    {
        var allowed = await guard.CheckAsync(
            userId.Value,
            IdentityPermissions.UsersResetTwoFactor,
            cancellationToken);
        if (allowed.IsFailure)
            return (ResetTwoFactorError)allowed.Error;

        if (currentUser.UserId == userId.ToString())
            return (ResetTwoFactorError)new OwnSecondStepError();

        if (await steps.FindUserAsync(userId.ToString()) is not { } user)
            return (ResetTwoFactorError)new UserNotFoundError(userId.Value);

        if (!user.TwoFactorEnabled)
            return (ResetTwoFactorError)new TwoFactorOffError();

        return await resets.ResetAsync(user, TwoFactorResets.ByAdministrator, currentUser.UserId, cancellationToken)
            ? new Success()
            : (ResetTwoFactorError)new ConcurrencyConflictError();
    }
}
