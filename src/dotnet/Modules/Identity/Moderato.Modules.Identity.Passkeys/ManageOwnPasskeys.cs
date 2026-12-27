using System.Buffers.Text;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.Authorization;
using Moderato.Context;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Results;

namespace Moderato.Modules.Identity.Passkeys;

// On the account page. Adding and removing asks the password again: a passkey is a way in that stays.
[OnlyInApp]
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class ManageOwnPasskeys(
    PasskeyAccounts passkeys,
    PasskeyAdditions additions,
    OwnPasswordCheck passwords,
    UserManager<IdentityModuleUser> users,
    ISecurityEventRecorder events,
    ICurrentUser currentUser,
    IAuditScopeFactory audits,
    ISecondStep? secondStep = null
)
{
    private Guid UserId => Guid.TryParse(currentUser.UserId, CultureInfo.InvariantCulture, out var id) ? id : default;

    public async Task<Result<OwnPasskeysResponse, OwnPasskeyError>> GetAsync()
    {
        if (await users.FindByIdAsync(UserId.ToString()) is not { } user)
            return new UserNotFoundError(UserId);

        return new OwnPasskeysResponse
        {
            IsAvailable = user.PasswordHash is not null,
            IsSecondStep = passkeys.IsSecondStep,
            Passkeys =
            [
                .. (await passkeys.ListAsync(user)).OrderBy(passkey => passkey.CreatedAt).Select(
                    passkey => new OwnPasskey
                    {
                        PasskeyId = Base64Url.EncodeToString(passkey.CredentialId),
                        Name = passkey.Name,
                        AddedAt = passkey.CreatedAt,
                    }),
            ],
        };
    }

    public async Task<Result<NewPasskeyResponse, OwnPasskeyError>> StartAsync(
        StartPasskeyRequest request,
        HttpContext context)
    {
        using var audit = audits.Begin("audit.identity.passkey-started");

        var known = await passwords.CheckAsync(UserId, request.CurrentPassword);
        if (known.IsFailure)
            return known.Failure;

        var question = await passkeys.AskNewAsync(known.Value, context);
        return new NewPasskeyResponse
        {
            Options = question.Options,
            SetUpToken = additions.Protect(UserId, question.State),
        };
    }

    // The token of the start is the proof of the password.
    public async Task<Result<PasskeyAddedResponse, OwnPasskeyError>> AddAsync(
        AddPasskeyRequest request,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.passkey-added");

        if (await users.FindByIdAsync(UserId.ToString()) is not { } user)
            return new UserNotFoundError(UserId);

        if (additions.Read(UserId, request.SetUpToken) is not { } state
            || !await passkeys.AddAsync(user, context, request.Credential, state, request.Name))
            return new PasskeyNotAddedError();

        var wasOn = user.TwoFactorEnabled;
        IReadOnlyList<string>? codes = null;
        if (passkeys.IsSecondStep)
        {
            codes = await secondStep!.TurnOnAsync(user, cancellationToken);
            if (!(await users.UpdateAsync(user)).Succeeded)
                return new ConcurrencyConflictError();
        }

        await RecordAsync(SecurityEventKeys.PasskeyAdded);
        if (!wasOn && user.TwoFactorEnabled)
            await RecordAsync(SecurityEventKeys.TwoFactorTurnedOn);

        return new PasskeyAddedResponse { RecoveryCodes = codes ?? [] };
    }

    public async Task<Result<OwnPasskeyError>> RemoveAsync(
        string passkeyId,
        RemovePasskeyRequest request,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.passkey-removed");

        var known = await passwords.CheckAsync(UserId, request.CurrentPassword);
        if (known.IsFailure)
            return known.Failure;

        var user = known.Value;
        if (!Base64Url.IsValid(passkeyId)
            || !await passkeys.RemoveAsync(user, Base64Url.DecodeFromChars(passkeyId), cancellationToken))
            return new PasskeyNotFoundError();

        var wasOn = user.TwoFactorEnabled;
        if (passkeys.IsSecondStep && (await passkeys.ListAsync(user)).Count == 1)
            await secondStep!.TurnOffWithoutAuthenticatorAsync(user, cancellationToken);

        if (!(await users.UpdateAsync(user)).Succeeded)
            return new ConcurrencyConflictError();

        await RecordAsync(SecurityEventKeys.PasskeyRemoved);
        if (wasOn && !user.TwoFactorEnabled)
            await RecordAsync(SecurityEventKeys.TwoFactorTurnedOff);

        return new Success();
    }

    private Task RecordAsync(string key)
    {
        var id = UserId.ToString(null, CultureInfo.InvariantCulture);
        return events.RecordAsync(new SecurityEvent(key) { AccountUserId = id, UserId = id }, CancellationToken.None);
    }
}
