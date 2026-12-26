using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Moderato.AspNetCore.Bff;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

// Sign-ins that start no session. The session cookie does not come along to the callback of the provider, so the
// protected state says who asked.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class OtherLogins : IBffEndpoints
{
    public const string AddPath = "/bff/login/add";
    public const string ProvePath = "/bff/login/prove";

    private const string AddItem = ".moderato.identity.add-login";
    private const string ProveItem = ".moderato.identity.prove-login";

    public void Map(RouteGroupBuilder bff)
    {
        // Only with AddLoginLinks() of the identity module: the person gets a mail about every new login.
        var known = ((IEndpointRouteBuilder)bff).ServiceProvider.GetRequiredService<IServiceProviderIsService>();
        if (!known.IsService(typeof(ILoginCodeMail)))
            return;

        bff.MapGet("/login/add", AddAsync);
        bff.MapGet("/login/prove", ProveAsync);
    }

    // Another site cannot start it: the session cookie (SameSite=Strict) does not come along with its links.
    private static async Task<IResult> AddAsync(
        HttpContext context,
        IOptions<BffOptions> bff,
        string? returnUrl,
        string scheme = BffDefaults.OpenIdConnectScheme)
    {
        var target = SignInPage.LocalPath(returnUrl);
        if (scheme != BffDefaults.OpenIdConnectScheme || !bff.Value.HasOpenIdConnect)
            return Problems.Create(
                StatusCodes.Status400BadRequest,
                BffProblemCodes.UnknownSignInScheme,
                "A login can only be added of an identity provider of /bff/schemes.");

        if (context.User.FindFirst(SessionClaims.Subject)?.Value is not { } user)
            return TypedResults.LocalRedirect(SignInPage.LoginUrlOf(context.Request, null, target, tenant: null));

        var state = StateOf(context, SessionTenants.TenantOf(context, context.User), target);
        state.Items[AddItem] = user;
        return TypedResults.Challenge(state, [scheme]);
    }

    private static async Task<IResult> ProveAsync(HttpContext context, PendingLoginStore pending)
    {
        if (await pending.ReadAsync(context) is not
            { Link: { IsCodeNeeded: false, IsOldSignInNeeded: true } link } question)
        {
            return TypedResults.LocalRedirect(
                SignInPage.UrlOf(context.Request, "/", SessionTenants.TenantOf(context, context.User)));
        }

        var state = StateOf(context, question.Tenant, question.ReturnUrl);
        state.Items[ProveItem] = question.Id;
        return TypedResults.Challenge(state, [link.Scheme]);
    }

    private static AuthenticationProperties StateOf(HttpContext context, TenantId? tenant, string target)
    {
        BffEndpointRouteBuilderExtensions.ReturnToTheRegisteredUrl(context);
        var state = BffEndpointRouteBuilderExtensions.SignInState(context, tenant, target);
        // The person is signed in there already, with the login that is not meant.
        state.SetParameter(OpenIdConnectParameterNames.Prompt, OpenIdConnectPrompt.Login);
        return state;
    }

    // True: this was no sign-in, and the answer is written.
    public static async Task<bool> TryHandleAsync(TokenValidatedContext context, ClaimsPrincipal idToken)
    {
        var items = context.Properties!.Items;
        if (OpenIdConnectLogin.Of(idToken, context.Scheme.Name, context.Scheme.DisplayName) is not { } login)
            return false;   // the BFF refuses a token without a subject

        string page;
        if (items.TryGetValue(AddItem, out var user))
            page = await AddedAsync(context, idToken, login, AppUserId.Parse(user!, CultureInfo.InvariantCulture));
        else if (items.TryGetValue(ProveItem, out var id))
            page = await ProvedAsync(context, login, id!);
        else
            return false;

        context.Response.Redirect(page);
        context.HandleResponse();
        return true;
    }

    // The person stopped at the provider: back to the page, still signed in.
    public static async Task<bool> TryCancelAsync(AccessDeniedContext context)
    {
        if (context.Properties?.Items.ContainsKey(AddItem) != true)
            return false;

        context.Response.Redirect(await EndOfAddingAsync(context.HttpContext, context.Properties, "stopped"));
        context.HandleResponse();
        return true;
    }

    private static async Task<string> AddedAsync(
        TokenValidatedContext context,
        ClaimsPrincipal idToken,
        UserLoginInfo login,
        AppUserId user)
    {
        var http = context.HttpContext;
        var ct = http.RequestAborted;
        var tenant = SessionTenants.RequestedIn(context.Properties);
        var bff = http.RequestServices.GetRequiredService<IOptions<BffOptions>>().Value;
        var named = SessionTenants.NamedByProvider(idToken, new AuthenticationProperties(), bff);
        // A provider that names tenants decides at every sign-in: this login could never be used here.
        if (tenant is not null && named.Count > 0 && !SessionTenants.TryChoose(named, tenant, out _))
            return await EndOfAddingAsync(http, context.Properties!, "refused");

        var (result, other) = await http.RequestServices.GetRequiredService<AppUserSessions>().InTenantAsync(
            tenant,
            user,
            sessionId: null,
            services => AddLoginAsync(services, login, user, ct),
            ct);
        if (other is null)
            return await EndOfAddingAsync(http, context.Properties!, result);

        var returnUrl = context.Properties!.RedirectUri ?? "/";
        await http.RequestServices.GetRequiredService<PendingLoginStore>().StartAsync(http, new PendingLogin
        {
            Id = PendingLoginStore.NewId(),
            UserId = user.Value,
            TenantId = tenant?.ToString(),
            ReturnUrl = returnUrl,
            MergedUserId = other.Id.Value,
            MergedName = other.DisplayName,
        });
        return await SessionTenants.UrlInTenantAsync(http, tenant, SignInPage.PathOf(returnUrl, tenant));
    }

    // Other: the user who has the login, when the two can become one.
    private static async Task<(string Result, AppUser? Other)> AddLoginAsync(
        IServiceProvider services,
        UserLoginInfo login,
        AppUserId user,
        CancellationToken ct)
    {
        var store = services.GetRequiredService<IAppUserStore>();
        if (await store.FindByIdAsync(user, ct) is not { IsEnabled: true })
            return ("refused", null);

        var owner = await store.FindByLoginAsync(login.LoginProvider, login.ProviderKey, ct);
        if (owner is null)
            return (await store.AddLoginAsync(user, login, ct) ? "added" : "in-use", null);

        if (owner.Id == user)
            return ("own", null);

        return ("in-use", owner.IsEnabled && services.GetService<IAppUserMerger>() is not null ? owner : null);
    }

    private static async Task<string> ProvedAsync(TokenValidatedContext context, UserLoginInfo login, string id)
    {
        var http = context.HttpContext;
        var ct = http.RequestAborted;
        var pending = http.RequestServices.GetRequiredService<PendingLoginStore>();
        if (await pending.FindAsync(id, ct) is not { Link: { } link } question)
            return await SessionTenants.UrlInTenantAsync(
                http,
                SessionTenants.RequestedIn(context.Properties),
                BffDefaults.SignInFailedPath);

        var owner = await http.RequestServices.GetRequiredService<AppUserSessions>().InTenantAsync(
            question.Tenant,
            user: null,
            sessionId: null,
            async services => await services.GetRequiredService<IAppUserStore>().FindByLoginAsync(
                login.LoginProvider,
                login.ProviderKey,
                ct),
            ct);
        if (owner?.Id.Value == question.UserId)
            return await http.RequestServices.GetRequiredService<LoginLinks>().FinishAsync(http, question);

        await pending.SaveAsync(question with { Link = link with { IsOtherAccount = true } }, ct);
        return await SessionTenants.UrlInTenantAsync(
            http,
            question.Tenant,
            SignInPage.PathOf(question.ReturnUrl, question.Tenant));
    }

    // The page the user came from shows the result.
    public static ValueTask<string> EndOfAddingAsync(
        HttpContext context,
        TenantId? tenant,
        string returnUrl,
        string result) =>
        SessionTenants.UrlInTenantAsync(
            context,
            tenant,
            $"{returnUrl}{(returnUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?')}login={result}");

    private static ValueTask<string> EndOfAddingAsync(
        HttpContext context,
        AuthenticationProperties state,
        string result) =>
        EndOfAddingAsync(context, SessionTenants.RequestedIn(state), state.RedirectUri ?? "/", result);
}
