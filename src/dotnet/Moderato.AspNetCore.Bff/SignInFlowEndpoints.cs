using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Bff;

// /bff/sign-in: the server decides the step (ADR-0069), the page only shows it.
internal static class SignInFlowEndpoints
{
    private const int MaxUserNameLength = 256;

    public static void Map(RouteGroupBuilder bff, bool hasLocalAccounts, bool hasPasskeys)
    {
        var group = bff.MapGroup(BffDefaults.SignInSegment).AddEndpointFilter(RequireHeaderAsync);
        group.MapGet("", ShowAsync);
        group.MapPost("/restart", RestartAsync);
        group.MapPost("/steps/{name}", CompleteStepAsync);
        if (!hasLocalAccounts)
            return;

        group.MapPost("/identifier", IdentifyAsync);
        group.MapPost("/password", CheckPasswordAsync);
        if (!hasPasskeys)
            return;

        group.MapPost("/passkey/options", AskPasskeyAsync);
        group.MapPost("/passkey", CheckPasskeyAsync);
    }

    // Also without a session cookie: another site cannot send the header, so it cannot sign anybody in (login CSRF).
    private static ValueTask<object?> RequireHeaderAsync(
        EndpointFilterInvocationContext invocation,
        EndpointFilterDelegate next)
    {
        var context = invocation.HttpContext;
        context.Response.Headers.CacheControl = "no-store";
        return context.Request.Headers[BffDefaults.CsrfHeaderName] == BffDefaults.CsrfHeaderValue
            ? next(invocation)
            : ValueTask.FromResult<object?>(Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.CsrfHeaderRequired,
                $"The sign-in needs the header {BffDefaults.CsrfHeaderName}: {BffDefaults.CsrfHeaderValue}."));
    }

    private static async Task<IResult> ShowAsync(
        HttpContext context,
        SignInFlowStore flows,
        string? returnUrl,
        string? tenant)
    {
        if (await FindReturnStepAsync(context, returnUrl) is var (_, asked))
            return TypedResults.Ok(asked);

        var flow = await flows.ReadAsync(context, context.RequestAborted);
        return flow switch
        {
            null => TypedResults.Ok(await StartAsync(context, returnUrl, tenant)),
            { UserId: null, UserName: "" } => TypedResults.Ok(
                await StartAsync(context, flow.ReturnUrl, flow.RequestedTenant)),
            { UserId: null } => TypedResults.Ok(await PasswordStateAsync(context, flow)),
            _ => await NextAsync(context, flow),
        };
    }

    private static async Task<IResult> RestartAsync(
        HttpContext context,
        SignInFlowStore flows,
        string? returnUrl,
        string? tenant)
    {
        foreach (var step in context.RequestServices.GetServices<IReturnStep>())
            await step.ForgetAsync(context);
        var flow = await flows.ReadAsync(context, context.RequestAborted);
        await flows.RemoveAsync(context, context.RequestAborted);
        return TypedResults.Ok(
            await StartAsync(context, flow?.ReturnUrl ?? returnUrl, flow?.RequestedTenant ?? tenant));
    }

    // Says nothing about whether the account exists.
    private static async Task<IResult> IdentifyAsync(
        HttpContext context,
        IdentifierRequest request,
        SignInFlowStore flows)
    {
        var userName = request.UserName?.Trim() ?? "";
        if (userName.Length is 0 or > MaxUserNameLength)
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.SignInUserNameRequired,
                $"The sign-in needs a user name of at most {MaxUserNameLength} characters.");

        var flow = new SignInFlow(SignInPage.LocalPath(request.ReturnUrl), request.Tenant, userName);
        await flows.WriteAsync(context, flow, context.RequestAborted);
        return TypedResults.Ok(await PasswordStateAsync(context, flow));
    }

    // One answer for every failure (no account enumeration); the log never holds the user name or password.
    private static async Task<IResult> CheckPasswordAsync(
        HttpContext context,
        PasswordRequest request,
        SignInFlowStore flows,
        LocalSignIn localSignIn,
        LocalSignInRateLimiter rateLimiter,
        ILoggerFactory logger)
    {
        if (await flows.ReadAsync(context, context.RequestAborted) is not { UserId: null, UserName: not "" } flow)
            return OtherStep();

        var log = logger.CreateLogger(typeof(SignInFlowEndpoints));
        if (!rateLimiter.TryAcquire(
            context.Connection.RemoteIpAddress,
            localSignIn.NormalizeUserName(flow.UserName),
            out var retryAfter))
        {
            // Only logged: an audit record per refused attempt would let an attacker fill the audit log.
            BffLog.LocalSignInFailed(log, "rate-limited");
            context.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(
                CultureInfo.InvariantCulture);
            return Problems.Create(
                StatusCodes.Status429TooManyRequests,
                BffProblemCodes.SignInRateLimited,
                "Too many sign-in attempts. Wait a moment and try again.");
        }

        var outcome = await localSignIn.CheckPasswordAsync(flow.UserName, request.Password ?? "");
        if (outcome.Account is not { } account)
        {
            BffLog.LocalSignInFailed(log, outcome.FailureReason ?? "unknown");
            await BffSecurityEvents.LocalSignInFailedAsync(context, outcome);
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.CredentialsRefused,
                "The user name or password is not right, or the account is locked for a while.");
        }

        return await NextAsync(
            context,
            flow with { UserId = account.Id, SecurityStamp = account.SecurityStamp },
            isChanged: true);
    }

    private static async Task<IResult> AskPasskeyAsync(
        HttpContext context,
        PasskeyOptionsRequest request,
        SignInFlowStore flows,
        IPasskeySignIn passkeys)
    {
        var question = await passkeys.AskAsync(context);
        var flow = new SignInFlow(SignInPage.LocalPath(request.ReturnUrl), request.Tenant, "")
        {
            StepState = question.State,
        };
        await flows.WriteAsync(context, flow, context.RequestAborted);
        var state = await StartAsync(context, flow.ReturnUrl, flow.RequestedTenant);
        return TypedResults.Ok(state with { Data = new PasskeyOptions(question.Options) });
    }

    // A passkey with user verification is something the user has and is or knows: it replaces the second step too.
    private static async Task<IResult> CheckPasskeyAsync(
        HttpContext context,
        PasskeyRequest request,
        SignInFlowStore flows,
        IPasskeySignIn passkeys,
        LocalSignIn localSignIn,
        ILoggerFactory logger)
    {
        if (await flows.ReadAsync(context, context.RequestAborted)
            is not { UserId: null, UserName: "", StepState: { } state } flow)
            return OtherStep();

        await flows.RemoveAsync(context, context.RequestAborted);   // one answer per challenge
        var userId = await passkeys.CheckAsync(context, request.Credential ?? "", state);
        if (userId is null || await localSignIn.FindForPasskeyAsync(userId) is not { } account)
        {
            const string reason = "passkey-refused";
            var log = logger.CreateLogger(typeof(SignInFlowEndpoints));
            BffLog.LocalSignInFailed(log, reason);
            await BffSecurityEvents.LocalSignInFailedAsync(
                context,
                new LocalSignInOutcome(null, reason) { UserId = userId });
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.PasskeyRefused,
                "This passkey cannot sign in here.");
        }

        return await NextAsync(
            context,
            flow with
            {
                UserId = account.Id,
                UserName = account.Name,
                SecurityStamp = account.SecurityStamp,
                StepState = null,
                CompletedSteps = [.. SecondSteps(context)],
                HasSecondStep = true,
            },
            isChanged: true);
    }

    private static IEnumerable<string> SecondSteps(HttpContext context) =>
        context.RequestServices.GetServices<ISignInStep>()
            .Where(step => step.Order == SignInStepOrder.SecondStep)
            .Select(step => step.Name);

    private static async Task<IResult> CompleteStepAsync(
        HttpContext context,
        string name,
        [FromBody] JsonElement input,
        SignInFlowStore flows,
        string? returnUrl)
    {
        if (await FindReturnStepAsync(context, returnUrl) is var (asker, asked))
        {
            if (asked.Step != name)
                return OtherStep();

            var answered = await asker.CompleteAsync(context, SignInPage.LocalPath(returnUrl), input);
            return answered.Refusal ?? (answered.State is { } state ? TypedResults.Ok(state) : OtherStep());
        }

        var ct = context.RequestAborted;
        if (context.RequestServices.GetService<LocalSignIn>() is not { } localSignIn
            || await flows.ReadAsync(context, ct) is not { UserId: { } userId } flow
            || await localSignIn.FindAsync(userId, flow.SecurityStamp) is null
            || await NextStepAsync(context, flow) is not { } step
            || step.Name != name)
            return OtherStep();

        var result = await step.CompleteAsync(context, flow, input, ct);
        if (result.Refusal is not null)
            return result.Refusal;

        if (!result.IsDone)
        {
            await flows.WriteAsync(context, result.Flow, ct);
            return TypedResults.Ok(await StateOfAsync(step, result.Flow, result.Data, ct));
        }

        return await NextAsync(
            context,
            result.Flow with
            {
                CompletedSteps = [.. result.Flow.CompletedSteps, step.Name],
                StepState = null,
                HasSecondStep = flow.HasSecondStep || step.Order != SignInStepOrder.ChangePassword,
            },
            isChanged: true);
    }

    private static async Task<(IReturnStep Step, SignInState State)?> FindReturnStepAsync(
        HttpContext context,
        string? returnUrl)
    {
        foreach (var step in context.RequestServices.GetServices<IReturnStep>())
        {
            if (await step.FindAsync(context, SignInPage.LocalPath(returnUrl)) is { } state)
                return (step, state);
        }

        return null;
    }

    // The only place that signs in: after the last step.
    private static async Task<IResult> NextAsync(HttpContext context, SignInFlow flow, bool isChanged = false)
    {
        var services = context.RequestServices;
        var flows = services.GetRequiredService<SignInFlowStore>();
        var ct = context.RequestAborted;
        var account = await services.GetRequiredService<LocalSignIn>().FindAsync(flow.UserId!, flow.SecurityStamp);
        if (account is null)
        {
            await flows.RemoveAsync(context, ct);
            return TypedResults.Ok(await StartAsync(context, flow.ReturnUrl, flow.RequestedTenant));
        }

        var tenant = await RequestedTenantAsync(context, flow.RequestedTenant);
        flow = flow with { IsSecondStepRequired = IsSecondStepRequired(services, flow, account, tenant) };
        if (await NextStepAsync(context, flow) is { } step)
        {
            if (isChanged)
                await flows.WriteAsync(context, flow, ct);
            return TypedResults.Ok(await StateOfAsync(step, flow, data: null, ct));
        }

        if (flow is { IsSecondStepRequired: true, HasSecondStep: false })
        {
            throw new InvalidOperationException(
                "A local account needs a second step here, but the app offers none: add AddTwoFactor(...) of "
                + "Moderato.Modules.Identity.TwoFactor.");
        }

        var properties = new AuthenticationProperties();
        SignInProof.OfApp(properties, flow.HasSecondStep, services.GetRequiredService<TimeProvider>().GetUtcNow());
        await flows.RemoveAsync(context, ct);
        var url = await TenantSignIn.SignInAsync(
            context,
            BffClaims.ToLocalSessionPrincipal(
                account,
                BffDefaults.LocalScheme,
                services.GetRequiredService<IOptions<BffOptions>>().Value,
                services.GetRequiredService<IOptions<PermissionOptions>>().Value.ClaimType),
            tenant,
            flow.ReturnUrl,
            properties);
        return TypedResults.Ok(new SignInState(SignInState.Done) { Url = url });
    }

    // Asked during the sign-in, so nobody signs in first to hear it at the next request.
    private static bool IsSecondStepRequired(
        IServiceProvider services,
        SignInFlow flow,
        LocalAccount account,
        TenantId? tenant) =>
        StepUp.Of(flow.ReturnUrl)?.HasSecondStep == true
        || services.GetRequiredService<SignInRequirements>().OfRoles(account.Roles, tenant)
            .Any(requirement => requirement.HasSecondStep);

    private static async Task<SignInState> StateOfAsync(
        ISignInStep step,
        SignInFlow flow,
        object? data,
        CancellationToken ct) =>
        new(step.Name) { UserName = flow.UserName, Data = data ?? await step.DescribeAsync(flow, ct) };

    private static async Task<ISignInStep?> NextStepAsync(HttpContext context, SignInFlow flow)
    {
        foreach (var step in context.RequestServices.GetServices<ISignInStep>().OrderBy(step => step.Order))
        {
            if (!flow.CompletedSteps.Contains(step.Name) && await step.IsNeededAsync(flow, context.RequestAborted))
                return step;
        }

        return null;
    }

    private static async Task<SignInState> StartAsync(HttpContext context, string? returnUrl, string? tenant)
    {
        var services = context.RequestServices;
        var bff = services.GetRequiredService<IOptions<BffOptions>>().Value;
        var offered = await SignInPage.OfferedAsync(
            bff,
            services.GetRequiredService<IAuthenticationSchemeProvider>());
        var target = SignInPage.LocalPath(returnUrl);
        var requested = await RequestedTenantAsync(context, tenant);
        return new SignInState(SignInState.Identifier)
        {
            HasLocalAccounts = offered.Any(scheme => scheme.Name == BffDefaults.LocalScheme),
            HasPasskeys = services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IPasskeySignIn)),
            Methods =
            [
                .. offered.Where(scheme => scheme.Name != BffDefaults.LocalScheme).Select(
                    scheme => new SignInMethod(
                        scheme.Name,
                        scheme.DisplayName == OpenIdConnectDefaults.DisplayName ? null : scheme.DisplayName,
                        SignInPage.LoginUrlOf(context.Request, scheme.Name, target, requested))),
            ],
            ContinueAs = ContinueAs(context, bff, offered, requested, target),
        };
    }

    private static ContinueAs? ContinueAs(
        HttpContext context,
        BffOptions bff,
        IReadOnlyList<AuthenticationScheme> offered,
        TenantId? requested,
        string target)
    {
        var user = context.User;
        if (!ScreenLock.IsUnlock(target)
            && StepUp.Of(target) is null
            && user.Identity?.IsAuthenticated == true
            && (requested is null || SessionTenants.NameOf(context, user) == SessionTenants.NameOf(requested)))
            return new ContinueAs(
                user.FindFirst(BffClaims.Name)?.Value ?? user.Identity.Name ?? "",
                SignInPage.LoginUrlOf(context.Request, null, target, requested));

        return RememberedUser.Read(context, bff) is { } last && offered.Any(scheme => scheme.Name == last.Scheme)
            ? new ContinueAs(last.Name, SignInPage.LoginUrlOf(context.Request, last.Scheme, target, requested))
            : null;
    }

    private static async Task<SignInState> PasswordStateAsync(HttpContext context, SignInFlow flow)
    {
        var page = context.RequestServices.GetRequiredService<IOptions<BffOptions>>().Value.ForgotPasswordPath;
        return new SignInState(SignInState.Password)
        {
            UserName = flow.UserName,
            HasLocalAccounts = true,
            ForgotPasswordUrl = string.IsNullOrEmpty(page)
                ? null
                : SignInPage.UrlOf(
                    context.Request,
                    page,
                    flow.ReturnUrl,
                    await RequestedTenantAsync(context, flow.RequestedTenant)),
        };
    }

    private static async Task<TenantId?> RequestedTenantAsync(HttpContext context, string? tenant) =>
        (await SessionTenants.TenantOfRequestAsync(context, context.RequestAborted))?.Id
        ?? (SessionTenants.IsMultiTenant(context) && TenantId.TryParse(tenant, null, out var id) ? id : null);

    private static IResult OtherStep() => Problems.Create(
        StatusCodes.Status409Conflict,
        BffProblemCodes.SignInStepMismatch,
        "The sign-in is at another step. GET /bff/sign-in tells which.");
}

// The options for the browser, as the JSON text it parses itself.
internal sealed record PasskeyOptions(string Options);
