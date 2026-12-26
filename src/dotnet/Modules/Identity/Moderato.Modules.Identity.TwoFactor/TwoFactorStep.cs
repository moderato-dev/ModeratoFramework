using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Bff;
using Moderato.Modules.Identity.Infrastructure;
using Problems = Moderato.AspNetCore.ProblemDetails.Problems;

namespace Moderato.Modules.Identity.TwoFactor;

// After the password: the code of the authenticator app, a passkey, or a way back.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class TwoFactorStep(
    SecondSteps steps,
    TwoFactorResets resets,
    TwoFactorSettings settings,
    TimeProvider time
) : ISignInStep
{
    internal const string StepName = "two-factor";

    public SignInStepOrder Order => SignInStepOrder.SecondStep;

    public string Name => StepName;

    public async Task<bool> IsNeededAsync(SignInFlow flow, CancellationToken ct) =>
        (await UserOfAsync(flow)).TwoFactorEnabled;

    public async Task<object?> DescribeAsync(SignInFlow flow, CancellationToken ct)
    {
        var user = await UserOfAsync(flow);
        var row = await steps.RowOfAsync(user, ct);
        return new SecondStepQuestion
        {
            HasAuthenticator = row.AuthenticatorKey is not null,
            HasPasskey = await steps.HasPasskeyAsync(user, ct),
            HasRecoveryCodes = settings.WaysBack.HasRecoveryCodes && row.RecoveryCodeHashes.Length > 0,
            HasMailReset = resets.CanSend(TwoFactorResets.ByMail, user),
            HasPhoneReset = resets.CanSend(TwoFactorResets.ByPhone, user),
            CodeSentBy = AskedOf(flow).Way,
        };
    }

    public async Task<SignInStepResult> CompleteAsync(
        HttpContext context,
        SignInFlow flow,
        JsonElement input,
        CancellationToken ct)
    {
        var user = await UserOfAsync(flow);
        var answer = StepJson.Read(input);
        var code = answer.Code ?? "";
        switch (answer.Action)
        {
            case "send-mail":
                return await SendAsync(TwoFactorResets.ByMail, user, flow, ct);
            case "send-phone":
                return await SendAsync(TwoFactorResets.ByPhone, user, flow, ct);
            case "ask-passkey" when steps.Passkeys is { } passkeys:
                return await AskPasskeyAsync(passkeys, user, context, flow, ct);
            case "authenticator" when await steps.CheckAuthenticatorAsync(user, code, ct):
            case "recovery-code" when await steps.UseRecoveryCodeAsync(user, code, ct):
            case "passkey" when await CheckPasskeyAsync(user, context, flow, answer.Credential):
                return new SignInStepResult(flow);
            case "reset-code" when await ResetAsync(user, flow, code, ct):
                return new SignInStepResult(flow with { SecurityStamp = user.SecurityStamp });
            default:
                await BffSecurityEvents.LocalSignInFailedAsync(
                    context,
                    new LocalSignInOutcome(null, "second-step-refused") { UserId = flow.UserId });
                return new SignInStepResult(flow, Problems.From(new SecondStepRefusedError()));
        }
    }

    private async Task<SignInStepResult> SendAsync(
        string way,
        IdentityModuleUser user,
        SignInFlow flow,
        CancellationToken ct)
    {
        if (!resets.CanSend(way, user))
            return new SignInStepResult(flow, Problems.From(new SecondStepRefusedError()));

        if (await resets.SendCodeAsync(way, user, ct) is not { } code)
            return new SignInStepResult(flow, Problems.From(new ResetCodeTooSoonError()));

        var asked = AskedOf(flow) with
        {
            Way = way,
            Code = code,
            ExpiresAt = time.GetUtcNow() + TwoFactorResets.CodeLifetime,
        };
        return new SignInStepResult(flow with { StepState = StepJson.Write(asked) }) { IsDone = false };
    }

    private async Task<bool> ResetAsync(IdentityModuleUser user, SignInFlow flow, string code, CancellationToken ct)
    {
        if (AskedOf(flow) is not { Way: { } way, Code: { } expected } sent
            || !resets.CanSend(way, user))
            return false;

        return await steps.AttemptAsync(
                user,
                () => Task.FromResult(sent.ExpiresAt > time.GetUtcNow() && StepJson.AreEqual(code, expected)))
            && await resets.ResetAsync(user, way, by: null, ct);
    }

    private async Task<SignInStepResult> AskPasskeyAsync(
        IPasskeyAccounts passkeys,
        IdentityModuleUser user,
        HttpContext context,
        SignInFlow flow,
        CancellationToken ct)
    {
        var question = await passkeys.AskAsync(user, context);
        var asked = AskedOf(flow) with { Passkey = question.State };
        var described = (SecondStepQuestion)(await DescribeAsync(flow, ct))!;
        return new SignInStepResult(flow with { StepState = StepJson.Write(asked) })
        {
            IsDone = false,
            Data = described with { PasskeyOptions = question.Options },
        };
    }

    private async Task<bool> CheckPasskeyAsync(
        IdentityModuleUser user,
        HttpContext context,
        SignInFlow flow,
        string? credential)
    {
        if (steps.Passkeys is not { } passkeys
            || credential is null
            || AskedOf(flow).Passkey is not { } state
            || !await passkeys.CheckAsync(user, context, credential, state))
            return false;

        // The right password alone does not clear the failed ones: the second step does.
        user.AccessFailedCount = 0;
        return await steps.SaveAsync(user);
    }

    private async Task<IdentityModuleUser> UserOfAsync(SignInFlow flow) =>
        await steps.FindUserAsync(flow.UserId!)
        ?? throw new InvalidOperationException("The account of this sign-in is gone.");

    private static AskedState AskedOf(SignInFlow flow) => StepJson.Read<AskedState>(flow.StepState) ?? new();

    // Both stay: a user who asked for a code can still try a passkey first.
    private sealed record AskedState
    {
        public string? Way { get; init; }

        public string? Code { get; init; }

        public DateTimeOffset ExpiresAt { get; init; }

        public string? Passkey { get; init; }
    }
}
