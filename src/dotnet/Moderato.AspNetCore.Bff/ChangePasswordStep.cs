using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class ChangePasswordStep(
    LocalSignIn localSignIn,
    IOptions<IdentityOptions> identity
) : ISignInStep
{
    public const string StepName = "change-password";

    private const string NewPasswordField = "newPassword";

    public SignInStepOrder Order => SignInStepOrder.ChangePassword;

    public string Name => StepName;

    public Task<bool> IsNeededAsync(SignInFlow flow, CancellationToken ct) =>
        localSignIn.MustChangePasswordAsync(flow.UserId!);

    public Task<object?> DescribeAsync(SignInFlow flow, CancellationToken ct)
    {
        var rules = identity.Value.Password;
        return Task.FromResult<object?>(new PasswordRules(
            rules.RequiredLength,
            rules.RequiredUniqueChars,
            rules.RequireDigit,
            rules.RequireLowercase,
            rules.RequireUppercase,
            rules.RequireNonAlphanumeric));
    }

    public async Task<SignInStepResult> CompleteAsync(
        HttpContext context,
        SignInFlow flow,
        JsonElement input,
        CancellationToken ct)
    {
        var password = input.ValueKind == JsonValueKind.Object
            && input.TryGetProperty(NewPasswordField, out var value)
            && value.ValueKind == JsonValueKind.String
                ? value.GetString()!
                : "";
        var change = await localSignIn.ChangePasswordAsync(flow.UserId!, password);
        if (change.Refusals.Count > 0)
            return new SignInStepResult(flow, Refused(change.Refusals));

        await BffSecurityEvents.PasswordChangedAsync(context, flow.UserId!);
        return new SignInStepResult(flow with { SecurityStamp = change.SecurityStamp });
    }

    private static ProblemHttpResult Refused(IReadOnlyList<PasswordRefusal> refusals) => TypedResults.Problem(
        detail: "The new password does not follow the rules.",
        statusCode: StatusCodes.Status400BadRequest,
        extensions: new Dictionary<string, object?>
        {
            ["code"] = BffProblemCodes.PasswordRefused,
            ["reasons"] = refusals,
        });
}

internal sealed record PasswordRules(
    int MinLength,
    int MinUniqueCharacters,
    bool IsDigitRequired,
    bool IsLowercaseRequired,
    bool IsUppercaseRequired,
    bool IsSymbolRequired
);
