using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Bff;
using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Infrastructure;
using Problems = Moderato.AspNetCore.ProblemDetails.Problems;

namespace Moderato.Modules.Identity.TwoFactor;

// After a reset, or when a role or an action needs one, there is no session before the account has a new second step.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class SetUpTwoFactorStep(
    SecondSteps steps,
    AuthenticatorKeys keys
) : ISignInStep
{
    public SignInStepOrder Order => SignInStepOrder.SetUpSecondStep;

    public string Name => "set-up-two-factor";

    // Also once it is set up: the user first sees the recovery codes.
    public async Task<bool> IsNeededAsync(SignInFlow flow, CancellationToken ct) =>
        StateOf(flow) is { IsSetUp: true }
        || flow is { IsSecondStepRequired: true, HasSecondStep: false }
        || (await steps.RowOfAsync(await UserOfAsync(flow), ct)).IsSetUpRequired;

    public Task<object?> DescribeAsync(SignInFlow flow, CancellationToken ct) =>
        Task.FromResult<object?>(Question with { IsSetUp = StateOf(flow)?.IsSetUp == true });

    public async Task<SignInStepResult> CompleteAsync(
        HttpContext context,
        SignInFlow flow,
        JsonElement input,
        CancellationToken ct)
    {
        var user = await UserOfAsync(flow);
        var answer = StepJson.Read(input);
        var state = StateOf(flow);
        if (state is { IsSetUp: true })
            return new SignInStepResult(flow);

        switch (answer.Action)
        {
            case "ask-authenticator":
                var created = keys.Create(user);
                return GoOn(
                    flow,
                    new SetUpState { Authenticator = created.State },
                    Question with { Key = created.Key, Uri = created.Uri });
            case "ask-passkey" when steps.Passkeys is { } passkeys:
                var question = await passkeys.AskNewAsync(user, context);
                return GoOn(
                    flow,
                    new SetUpState { Passkey = question.State },
                    Question with { PasskeyOptions = question.Options });
            case "authenticator" when state?.Authenticator is { } pending
                && await steps.SetAuthenticatorAsync(user, pending, answer.Code ?? "", ct) is { } set:
                return Shown(flow, set);
            case "passkey" when state?.Passkey is { } pending
                && await AddPasskeyAsync(user, context, answer, pending, ct) is { } added:
                return Shown(flow, added);
            default:
                return new SignInStepResult(flow, Problems.From(new SecondStepRefusedError()));
        }
    }

    private SetUpQuestion Question => new() { CanAddPasskey = steps.Passkeys is not null };

    private async Task<SetUpResult?> AddPasskeyAsync(
        IdentityModuleUser user,
        HttpContext context,
        StepAnswer answer,
        string state,
        CancellationToken ct)
    {
        if (answer.Credential is null
            || !await steps.Passkeys!.AddAsync(user, context, answer.Credential, state, answer.Name))
            return null;

        var codes = await steps.TurnOnAsync(user, ct);
        if (!await steps.SaveAsync(user))
            return null;

        await steps.RecordAsync(SecurityEventKeys.PasskeyAdded, user);
        await steps.RecordAsync(SecurityEventKeys.TwoFactorTurnedOn, user);
        return new SetUpResult(codes);
    }

    // The code just given counts: the step that asks for it does not come after.
    private SignInStepResult Shown(SignInFlow flow, SetUpResult result)
    {
        flow = flow with { CompletedSteps = [.. flow.CompletedSteps, TwoFactorStep.StepName] };
        return result.RecoveryCodes is { } codes
            ? GoOn(flow, new SetUpState { IsSetUp = true }, Question with { IsSetUp = true, RecoveryCodes = codes })
            : new SignInStepResult(flow);
    }

    private static SignInStepResult GoOn(SignInFlow flow, SetUpState state, SetUpQuestion question) =>
        new(flow with { StepState = StepJson.Write(state) }) { IsDone = false, Data = question };

    private static SetUpState? StateOf(SignInFlow flow) => StepJson.Read<SetUpState>(flow.StepState);

    private async Task<IdentityModuleUser> UserOfAsync(SignInFlow flow) =>
        await steps.FindUserAsync(flow.UserId!)
        ?? throw new InvalidOperationException("The account of this sign-in is gone.");

    private sealed record SetUpState
    {
        public string? Authenticator { get; init; }

        public string? Passkey { get; init; }

        public bool IsSetUp { get; init; }
    }
}
