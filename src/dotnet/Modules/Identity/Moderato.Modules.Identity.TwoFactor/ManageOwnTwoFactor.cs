using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Results;

namespace Moderato.Modules.Identity.TwoFactor;

// On the account page. Every change asks the password again; turning it on ends no session.
[OnlyInApp]
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManageOwnTwoFactor(
    SecondSteps steps,
    OwnPasswordCheck passwords,
    AuthenticatorKeys keys,
    TwoFactorSettings settings,
    ICurrentUser currentUser
)
{
    private Guid UserId => Guid.TryParse(currentUser.UserId, CultureInfo.InvariantCulture, out var id) ? id : default;

    public async Task<Result<OwnTwoFactorResponse, OwnTwoFactorError>> GetAsync(CancellationToken cancellationToken)
    {
        if (await steps.FindUserAsync(UserId.ToString()) is not { } user)
            return (OwnTwoFactorError)new UserNotFoundError(UserId);

        var row = await steps.RowOfAsync(user, cancellationToken);
        return new OwnTwoFactorResponse
        {
            IsAvailable = user.PasswordHash is not null,
            IsOn = user.TwoFactorEnabled,
            HasAuthenticator = row.AuthenticatorKey is not null,
            RecoveryCodesLeft = settings.WaysBack.HasRecoveryCodes
                ? RecoveryCodes.CountOf(row.RecoveryCodeHashes)
                : null,
        };
    }

    public async Task<Result<NewAuthenticatorResponse, OwnTwoFactorError>> StartAuthenticatorAsync(
        ConfirmPasswordRequest request)
    {
        var known = await passwords.CheckAsync(UserId, request.CurrentPassword);
        if (known.IsFailure)
            return (OwnTwoFactorError)known.Error;

        var created = keys.Create(known.Value);
        return new NewAuthenticatorResponse { Key = created.Key, Uri = created.Uri, SetUpToken = created.State };
    }

    // The token of the start is the proof of the password.
    public async Task<Result<RecoveryCodesResponse, OwnTwoFactorError>> SetAuthenticatorAsync(
        SetAuthenticatorRequest request,
        CancellationToken cancellationToken)
    {
        if (await steps.FindUserAsync(UserId.ToString()) is not { } user)
            return (OwnTwoFactorError)new UserNotFoundError(UserId);

        var set = await steps.SetAuthenticatorAsync(user, request.SetUpToken, request.Code, cancellationToken);
        return set is null
            ? (OwnTwoFactorError)new AuthenticatorCodeWrongError()
            : new RecoveryCodesResponse { RecoveryCodes = set.RecoveryCodes ?? [] };
    }

    public async Task<Result<OwnTwoFactorError>> TurnOffAsync(
        ConfirmPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var known = await passwords.CheckAsync(UserId, request.CurrentPassword);
        if (known.IsFailure)
            return (OwnTwoFactorError)known.Error;

        if (!known.Value.TwoFactorEnabled)
            return (OwnTwoFactorError)new TwoFactorOffError();

        return await steps.TurnOffAsync(known.Value, cancellationToken)
            ? new Success()
            : (OwnTwoFactorError)new ConcurrencyConflictError();
    }

    public async Task<Result<RecoveryCodesResponse, OwnTwoFactorError>> ReplaceRecoveryCodesAsync(
        ConfirmPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var known = await passwords.CheckAsync(UserId, request.CurrentPassword);
        if (known.IsFailure)
            return (OwnTwoFactorError)known.Error;

        if (!known.Value.TwoFactorEnabled)
            return (OwnTwoFactorError)new TwoFactorOffError();

        return await steps.ReplaceRecoveryCodesAsync(known.Value, cancellationToken) is { } codes
            ? new RecoveryCodesResponse { RecoveryCodes = codes }
            : (OwnTwoFactorError)new ConcurrencyConflictError();
    }
}
