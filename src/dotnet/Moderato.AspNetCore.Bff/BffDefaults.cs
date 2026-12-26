namespace Moderato.AspNetCore.Bff;

/// <summary>
/// Scheme names, paths, header and claim of the BFF: the contract of <c>@moderato-dev/shell</c> (<c>auth.ts</c>).
/// </summary>
public static class BffDefaults
{
    /// <summary>
    /// The service key of the <see cref="Microsoft.Extensions.Caching.Distributed.IDistributedCache"/> that holds the
    /// server-side sessions (ADR-0047).
    /// </summary>
    public const string SessionStoreKey = "Moderato.Bff.Session";

    /// <summary>
    /// The item of the sign-in's <c>AuthenticationProperties</c> with the tenant id the user asked for, absent when
    /// none: a sign-in handler refuses a user who does not belong to it.
    /// </summary>
    public const string RequestedTenantItem = ".moderato.bff.requested-tenant";

    /// <summary>The configuration section of <see cref="BffOptions"/>.</summary>
    public const string SectionName = "Moderato:Bff";

    /// <summary>The session cookie scheme: default for authenticate, challenge (401) and forbid (403).</summary>
    public const string CookieScheme = "Moderato.Bff.Cookie";

    /// <summary>
    /// The OpenID Connect scheme: only <c>/bff/login</c> challenges it, only <c>/bff/logout</c> signs out of it.
    /// </summary>
    public const string OpenIdConnectScheme = "Moderato.Bff.OpenIdConnect";

    /// <summary>
    /// The Windows sign-in scheme (Negotiate: Kerberos/NTLM, ADR-0036), added by
    /// <see cref="BffHostApplicationBuilderExtensions.AddModeratoBffWindowsSignIn"/>: <c>/bff/login?scheme=windows</c>.
    /// </summary>
    public const string WindowsScheme = "windows";

    /// <summary>
    /// The local sign-in scheme (ASP.NET Core Identity accounts, ADR-0036), added by
    /// <see cref="BffHostApplicationBuilderExtensions.AddModeratoBffLocalSignIn{TUser}"/>:
    /// <c>/bff/login?scheme=local</c> redirects to <see cref="SignInPagePath"/>.
    /// </summary>
    public const string LocalScheme = "local";

    /// <summary>
    /// The sign-in page of the web app (<c>@moderato-dev/account</c>, ADR-0069): <c>/bff/login</c> goes there when the
    /// user has a choice or local accounts.
    /// </summary>
    public const string SignInPagePath = "/account";

    /// <summary>The page a refused sign-in ends on, in the same bundle as <see cref="SignInPagePath"/>.</summary>
    public const string SignInRefusedPath = "/sign-in-refused";

    // The page then says that signing in failed, not that the account has no access.
    internal const string SignInFailedPath = SignInRefusedPath + "?reason=failed";

    // The page then says that there is a user with this address already, and what to do.
    internal const string EmailKnownPath = SignInRefusedPath + "?reason=email-known";

    /// <summary>
    /// The steps of the sign-in page: <c>GET</c> tells the current one; every request needs <c>X-CSRF: 1</c>.
    /// </summary>
    public const string SignInStepsPath = "/bff" + SignInSegment;

    internal const string SignInSegment = "/sign-in";

    /// <summary>
    /// The anti-forgery header every fetch of the shell carries, value <see cref="CsrfHeaderValue"/>.
    /// </summary>
    public const string CsrfHeaderName = "X-CSRF";

    /// <summary>The required value of <see cref="CsrfHeaderName"/>.</summary>
    public const string CsrfHeaderValue = "1";

    /// <summary>
    /// The claim with the BFF's own random session id: <c>logoutUrl</c> carries it, <c>/bff/logout</c> checks it.
    /// </summary>
    public const string SessionIdClaimType = "bff_sid";

    /// <summary>
    /// The session claim with the sign-in scheme of the current login; absent: <see cref="OpenIdConnectScheme"/>.
    /// Logout signs out that scheme only.
    /// </summary>
    public const string SignInSchemeClaimType = "bff_scheme";

    /// <summary>The session claims with the names of the user's roles: only for the sign-in requirements. Permissions
    /// decide what a user may do.</summary>
    public const string RoleClaimType = "bff_role";

    /// <summary>
    /// <c>GET /bff/login?returnUrl=&lt;local path&gt;</c>: full-page navigation to the identity provider and back.
    /// <c>&amp;tenant=&lt;tenant id&gt;</c> asks for that tenant.
    /// </summary>
    public const string LoginPath = "/bff/login";

    /// <summary><c>GET /bff/logout?sid=&lt;session id&gt;&amp;returnUrl=&lt;local path&gt;</c>: ends the session of
    /// this tenant; with <c>&amp;everywhere=true</c> every session of the browser (ADR-0064).</summary>
    public const string LogoutPath = "/bff/logout";

    /// <summary><c>GET /bff/user</c> with <c>X-CSRF: 1</c>: the signed-in user, or 401.</summary>
    public const string UserPath = "/bff/user";

    /// <summary>
    /// <c>GET /bff/signed-in</c>: the page the shell's session-expired dialog signs in to
    /// (<c>/bff/login?returnUrl=/bff/signed-in</c>, a new tab): it posts <c>signed-in</c> on the
    /// <c>moderato-session</c> BroadcastChannel and closes itself (ADR-0047).
    /// </summary>
    public const string SignedInPath = "/bff/signed-in";

    /// <summary>
    /// The return address of a sign-in that uncovers a locked screen
    /// (<c>/bff/login?returnUrl=/bff/signed-in?unlock=true</c>): the user signs in again although there is a session.
    /// With <c>&amp;to=&lt;local path&gt;</c> it goes on to that page instead of closing the tab.
    /// </summary>
    public const string UnlockedPath = SignedInPath + "?unlock=true";

    /// <summary>Where the browser returns after an extra sign-in step; the value of <c>parameters.stepUp</c> of the
    /// problem follows it.</summary>
    public const string StepUpPath = SignedInPath + "?step-up=";

    /// <summary>
    /// The user's own sessions (<see cref="IUserSessions"/>), with <c>X-CSRF: 1</c>: <c>GET</c> lists them,
    /// <c>DELETE /bff/sessions/{id}</c> ends one, <c>DELETE</c> all (<c>?keepCurrent=true</c>: all others).
    /// </summary>
    public const string SessionsPath = "/bff" + SessionsSegment;

    internal const string SessionsSegment = "/sessions";

    /// <summary>
    /// <c>POST</c>, called by the identity provider with a signed <c>logout_token</c> (OpenID Connect Back-Channel
    /// Logout): ends the sessions of that sign-in, or all of the user. Register it at the identity provider.
    /// </summary>
    public const string BackChannelLogoutPath = "/bff" + BackChannelLogoutSegment;

    internal const string BackChannelLogoutSegment = "/backchannel-logout";

    /// <summary>
    /// <c>GET ?iss=&amp;sid=</c>, loaded by the identity provider in a frame (Front-Channel Logout, the only one of
    /// Entra ID): ends the sessions of that sign-in. Register it at the identity provider.
    /// </summary>
    public const string FrontChannelLogoutPath = "/bff" + FrontChannelLogoutSegment;

    internal const string FrontChannelLogoutSegment = "/frontchannel-logout";

    /// <summary>The sign-in schemes the shell's sign-in page offers (<c>GET</c>).</summary>
    public const string SchemesPath = "/bff/schemes";

    /// <summary>The page a sign-in to a suspended tenant ends on.</summary>
    public const string TenantSuspendedPath = "/bff/tenant-suspended";

    /// <summary>The page a sign-in ends on when the user does not belong to the requested tenant.</summary>
    public const string TenantNoAccessPath = "/bff/tenant-no-access";

    /// <summary>
    /// Where the identity provider returns the code (<c>redirect_uri</c>; register it at the identity provider).
    /// </summary>
    public const string CallbackPath = "/bff/signin-oidc";

    /// <summary>
    /// Where the identity provider returns after logout (<c>post_logout_redirect_uri</c>; register it too).
    /// </summary>
    public const string SignedOutCallbackPath = "/bff/signout-callback-oidc";
}
