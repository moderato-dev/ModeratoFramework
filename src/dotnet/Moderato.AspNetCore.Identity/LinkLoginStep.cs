using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity;

// The questions of @moderato-dev/account about a login: prove that the account is yours, or make one of two users.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class LinkLoginStep(
    PendingLoginStore pending,
    LoginLinks links,
    AppUserSessions sessions
) : IReturnStep
{
    public const string LinkName = "link-login";
    public const string MergeName = "merge-users";

    public async Task<SignInState?> FindAsync(HttpContext context, string returnUrl)
    {
        if (await pending.ReadAsync(context) is not { } question)
            return null;

        if (question.Link is { } link)
            return StateOf(context, link);

        // Only the user who asked, in the session of that moment.
        if (IsAskedBy(context, question))
            return new SignInState(MergeName) { Data = new MergeUsersData(question.MergedName ?? "") };

        await pending.RemoveAsync(context);
        return null;
    }

    public async Task<ReturnStepResult> CompleteAsync(HttpContext context, string returnUrl, JsonElement input)
    {
        var ct = context.RequestAborted;
        if (await pending.ReadAsync(context) is not { } question)
            return new ReturnStepResult(State: null);

        if (question.Link is null)
            return await MergeAsync(context, question);

        if (!question.Link.IsCodeNeeded)
            return new ReturnStepResult(StateOf(context, question.Link));

        var answer = input.Deserialize<LinkLoginAnswer>(JsonSerializerOptions.Web);
        if (answer?.IsNewCodeWanted == true)
        {
            return await links.SendCodeAsync(question, ct)
                ? new ReturnStepResult(StateOf(context, question.Link))
                : new ReturnStepResult(State: null, TooMany(context));
        }

        var checkedCode = await links.CheckCodeAsync(question, answer?.Code?.Trim() ?? "", ct);
        if (checkedCode == CodeAnswer.TooMany)
            return new ReturnStepResult(State: null, TooMany(context));

        if (checkedCode == CodeAnswer.Wrong)
        {
            return new ReturnStepResult(State: null, Problems.Create(
                StatusCodes.Status400BadRequest,
                IdentityProblemCodes.LoginCodeWrong,
                "The code is wrong or too old."));
        }

        var proved = question.Link with { IsCodeNeeded = false, Code = null };
        if (!proved.IsOldSignInNeeded)
            return Done(await links.FinishAsync(context, question));

        await pending.SaveAsync(question with { Link = proved }, ct);
        return new ReturnStepResult(StateOf(context, proved));
    }

    public Task ForgetAsync(HttpContext context) => pending.RemoveAsync(context);

    private async Task<ReturnStepResult> MergeAsync(HttpContext context, PendingLogin question)
    {
        var ct = context.RequestAborted;
        await pending.RemoveAsync(context);
        if (!IsAskedBy(context, question))
            return new ReturnStepResult(State: null);

        var user = AppUserId.From(question.UserId);
        var isMerged = await sessions.InTenantAsync(
            question.Tenant,
            user,
            context.User.FindFirst(BffDefaults.SessionIdClaimType)?.Value,
            services => services.GetRequiredService<IAppUserMerger>().MergeAsync(
                user,
                AppUserId.From(question.MergedUserId!.Value),
                ct),
            ct);
        return isMerged
            ? Done(await OtherLogins.EndOfAddingAsync(context, question.Tenant, question.ReturnUrl, "merged"))
            : new ReturnStepResult(State: null, Problems.Create(
                StatusCodes.Status409Conflict,
                IdentityProblemCodes.MergeRefused,
                "One of the two users is blocked, has a password of this app, or they have too many roles together."));
    }

    private static bool IsAskedBy(HttpContext context, PendingLogin question) =>
        context.User.FindFirst(SessionClaims.Subject)?.Value == AppUserId.From(question.UserId).ToString()
        && SessionTenants.TenantOf(context, context.User) == question.Tenant;

    private static ReturnStepResult Done(string url) => new(new SignInState(SignInState.Done) { Url = url });

    private static SignInState StateOf(HttpContext context, PendingLink link) => new(LinkName)
    {
        Data = new LinkLoginData(
            link.Email,
            link.IsCodeNeeded,
            link.IsOldSignInNeeded ? $"{context.Request.PathBase}{OtherLogins.ProvePath}" : null,
            link.IsOtherAccount),
    };

    private static IResult TooMany(HttpContext context)
    {
        context.Response.Headers.RetryAfter = $"{(int)PendingLoginStore.CountedFor.TotalSeconds}";
        return Problems.Create(
            StatusCodes.Status429TooManyRequests,
            IdentityProblemCodes.LoginCodeLimited,
            "Too many codes were asked or tried for this user.");
    }
}

// OldSignInUrl: null when that proof is not asked.
internal sealed record LinkLoginData(
    string Email,
    bool IsCodeNeeded,
    string? OldSignInUrl,
    bool IsOtherAccount
);

internal sealed record MergeUsersData(string Name);

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by System.Text.Json.")]
internal sealed record LinkLoginAnswer(string? Code = null, bool IsNewCodeWanted = false);
