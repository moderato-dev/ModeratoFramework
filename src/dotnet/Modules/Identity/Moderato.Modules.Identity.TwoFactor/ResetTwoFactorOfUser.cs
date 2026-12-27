using Moderato.Auditing.Abstractions;
using System.Diagnostics.CodeAnalysis;
using Moderato.AspNetCore.Identity;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.TwoFactor;

internal sealed record ResetTwoFactorOfUserCommand(AppUserId UserId);

// Who resets it takes a protection away: a person does it, never an AI client.
[OnlyInApp]
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ResetTwoFactorOfUser(
    SecondSteps steps,
    TwoFactorResets resets,
    UserGuard guard,
    ICurrentUser currentUser,
    IAuditScopeFactory audits
) : ICommandHandler<ResetTwoFactorOfUserCommand, Result<ResetTwoFactorError>>
{
    public async Task<Result<ResetTwoFactorError>> HandleAsync(
        ResetTwoFactorOfUserCommand command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.two-factor-reset");

        var allowed = await guard.CheckAsync(
            command.UserId.Value,
            IdentityPermissions.UsersResetTwoFactor,
            cancellationToken);
        if (allowed.IsFailure)
            return allowed.Failure;

        if (currentUser.UserId == command.UserId.ToString())
            return new OwnSecondStepError();

        if (await steps.FindUserAsync(command.UserId.ToString()) is not { } user)
            return new UserNotFoundError(command.UserId.Value);

        if (!user.TwoFactorEnabled)
            return new TwoFactorOffError();

        return await resets.ResetAsync(user, TwoFactorResets.ByAdministrator, currentUser.UserId, cancellationToken)
            ? new Success()
            : new ConcurrencyConflictError();
    }
}
