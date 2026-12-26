using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff;

// ASP.NET Core's cookie handler, except: every sign-in gets a new key, and signing out of one tenant keeps the cookie
// for the others.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the authentication system.")]
internal sealed class BffCookieHandler(
    IOptionsMonitor<CookieAuthenticationOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    BffTicketStore store
) : CookieAuthenticationHandler(options, logger, encoder)
{
    public const string EverywhereItem = ".moderato.bff.everywhere";
    public const string SignedOutByUserItem = ".moderato.bff.signed-out-by-user";
    public const string SigningInItem = "Moderato.Bff.SigningIn";

    private bool _isSessionChanged;

    protected override async Task HandleSignInAsync(ClaimsPrincipal user, AuthenticationProperties? properties)
    {
        await AuthenticateAsync();
        _isSessionChanged = true;

        // The base class renews the key it has read; a handler that reads none makes a new one.
        Context.Items[SigningInItem] = true;
        var signIn = new KeylessHandler(
            OptionsMonitor,
            Context.RequestServices.GetRequiredService<ILoggerFactory>(),
            UrlEncoder);
        await signIn.InitializeAsync(Scheme, Context);
        await signIn.SignInAsync(user, properties);
    }

    protected override async Task HandleSignOutAsync(AuthenticationProperties? properties)
    {
        _isSessionChanged = true;
        var isEverywhere = properties?.Items.Remove(EverywhereItem) == true;
        var isByUser = properties?.Items.Remove(SignedOutByUserItem) == true;
        if (isEverywhere || !SessionTenants.IsMultiTenant(Context))
        {
            await KeptSessions.EndAsync(Context, await store.EndBrowserAsync(Context, Context.RequestAborted));
            await base.HandleSignOutAsync(properties);
            await RecordAsync(isByUser, isEverywhere);
            return;
        }

        await KeptSessions.EndAsync(Context, await store.EndSessionAsync(Context, Context.RequestAborted));
        await RecordAsync(isByUser, isEverywhere: false);
        if (!string.IsNullOrEmpty(properties?.RedirectUri))
            Response.Redirect(properties.RedirectUri);
    }

    // Only what the user asked for: a session that expired or was refused also ends here.
    private Task RecordAsync(bool isByUser, bool isEverywhere) => isByUser
        ? BffSecurityEvents.SignedOutAsync(
            Context,
            Context.User,
            SessionTenants.TenantOf(Context, Context.User),
            isEverywhere)
        : Task.CompletedTask;

    protected override Task FinishResponseAsync() =>
        _isSessionChanged ? Task.CompletedTask : base.FinishResponseAsync();

    private sealed class KeylessHandler(
        IOptionsMonitor<CookieAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : CookieAuthenticationHandler(options, logger, encoder);
}

// A slow response must not put back a key that a sign-in in another tab replaced in the meantime.
internal sealed class BffCookieManager(
    IOptionsMonitor<BffSessionSettings> settings,
    TimeProvider time
) : ICookieManager
{
    public const string KeyGoneItem = "Moderato.Bff.KeyGone";

    private readonly ChunkingCookieManager _inner = new();

    public string? GetRequestCookie(HttpContext context, string key) => _inner.GetRequestCookie(context, key);

    public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options)
    {
        if (context.Items.ContainsKey(KeyGoneItem))
            return;

        // One cookie for the sessions of every tenant: a tenant with a shorter session does not shorten the cookie.
        var latest = time.GetUtcNow() + settings.CurrentValue.IdleTimeout;
        if (options.Expires < latest)
            options.Expires = latest;
        _inner.AppendResponseCookie(context, key, value, options);
    }

    public void DeleteCookie(HttpContext context, string key, CookieOptions options) =>
        _inner.DeleteCookie(context, key, options);
}
