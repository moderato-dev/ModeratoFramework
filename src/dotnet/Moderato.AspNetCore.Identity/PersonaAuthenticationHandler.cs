using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.AspNetCore.Identity;

// ADR-0036: signs in without a password, for tests without a browser; test environments only.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class PersonaAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    PersonaCatalog personas,
    IOptions<TenantResolutionOptions> tenancy
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        if (personas.Find(Request.Query[IdentityDefaults.PersonaQueryParameter]) is not { } persona)
        {
            await IdentityProblems.WriteAsync(
                Context,
                StatusCodes.Status400BadRequest,
                IdentityProblemCodes.UnknownPersona,
                "The persona is not in personas.json.");
            return;
        }

        if (properties.Items.TryGetValue(BffDefaults.RequestedTenantItem, out var requested)
            && requested != persona.TenantId?.ToString())
        {
            await RecordRefusedAsync("other-tenant", TenantId.TryParse(requested, null, out var other) ? other : null);
            await IdentityProblems.RefuseAsync(Context);
            return;
        }

        var tenant = persona.TenantId is { } id ? TenantId.From(id) : (TenantId?)null;
        if (await IsSuspendedAsync(tenant))
        {
            await RecordRefusedAsync("tenant-suspended", tenant);
            Response.Redirect(await UrlInTenantAsync(tenant, BffDefaults.TenantSuspendedPath));
            return;
        }

        var claims = new List<Claim> { new("sub", persona.Id), new(BffClaimNames.Name, persona.Name) };
        if (persona.Email is { Length: > 0 } email)
            claims.Add(new Claim(BffClaimNames.Email, email));
        if (tenant is { } tenantId)
            claims.Add(new Claim(tenancy.Value.ClaimType, tenantId.ToString()));
        var signIn = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name, BffClaimNames.Name, ClaimTypes.Role));

        var sessionClaims = claims.Where(claim => claim.Type != "sub").Append(
            new Claim(BffDefaults.SessionIdClaimType, Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(16))))
            .Append(new Claim(BffDefaults.SignInSchemeClaimType, Scheme.Name));
        if ((await Context.RequestServices.GetRequiredService<AppUserSessions>().SignInAsync(
            new ClaimsPrincipal(
                new ClaimsIdentity(sessionClaims, BffDefaults.CookieScheme, BffClaimNames.Name, ClaimTypes.Role)),
            Scheme.Name,
            new UserLoginInfo(Scheme.Name, persona.Id, Scheme.DisplayName),
            persona.Name,
            signIn,
            persona.Roles ?? [],
            Context.RequestAborted)).Session is not { } session)
        {
            await IdentityProblems.RefuseAsync(Context);
            return;
        }

        AppUserSignIn.Mark(properties);
        SignInProof.OfApp(properties, persona.HasSecondStep, TimeProvider.GetUtcNow());
        await Context.SignInAsync(BffDefaults.CookieScheme, session, properties);
        Response.Redirect(await UrlInTenantAsync(tenant, properties.RedirectUri ?? "/"));
    }

    private async Task<bool> IsSuspendedAsync(TenantId? tenant) =>
        tenant is { } id
        && Context.RequestServices.GetService<ITenantCatalog>() is { } catalog
        && await catalog.FindAsync(id, Context.RequestAborted) is { IsSuspended: true };

    private ValueTask<string> UrlInTenantAsync(TenantId? tenant, string localUrl) =>
        tenant is { } id && Context.RequestServices.GetService<TenantLinks>() is { } links
            ? links.PathOfAsync(id, localUrl, Context.RequestAborted)
            : ValueTask.FromResult(localUrl);

    private Task RecordRefusedAsync(string reason, TenantId? tenant) =>
        IdentitySecurityEvents.SignInFailedAsync(
            Context.RequestServices,
            Scheme.Name,
            reason,
            tenant,
            user: null,
            Context.RequestAborted);
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed class PersonaCatalog(
    IHostEnvironment environment,
    IOptions<ModeratoIdentityOptions> options
)
{
    private readonly Lazy<Dictionary<string, Persona>> _personas = new(
        () => Read(Path.Combine(environment.ContentRootPath, options.Value.Personas.File)));

    public Persona? Find(string? id) =>
        id is not null && _personas.Value.TryGetValue(id, out var persona) ? persona : null;

    private static Dictionary<string, Persona> Read(string path)
    {
        try
        {
            var personas = JsonSerializer.Deserialize<List<Persona>>(
                File.ReadAllText(path),
                JsonSerializerOptions.Web) ?? [];
            if (personas.Find(persona => persona is { Tenant.Length: > 0, TenantId: null }) is { } textOnly)
            {
                throw new InvalidOperationException(
                    $"Persona '{textOnly.Id}' in {path} has tenant '{textOnly.Tenant}' without its tenantId (the GUID "
                    + "of Moderato:MultiTenancy:Tenants).");
            }

            return personas.ToDictionary(
                persona => persona is { Id.Length: > 0, Name.Length: > 0 }
                    ? persona.Id
                    : throw new InvalidOperationException($"Every persona in {path} needs an id and a name."),
                StringComparer.Ordinal);
        }
        catch (Exception exception) when (exception is IOException or JsonException)
        {
            throw new InvalidOperationException(
                $"The personas file {path} cannot be read: {exception.Message}",
                exception);
        }
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection, authentication or System.Text.Json.")]
internal sealed record Persona(
    string Id,
    string Name,
    string? Tenant,
    Guid? TenantId,
    IReadOnlyList<string>? Roles,
    string? Email,
    bool HasSecondStep = false
);

internal static class BffClaimNames
{
    public const string Name = "name";
    public const string Email = "email";
}

internal static class IdentityProblems
{
    public static Task RefuseAsync(HttpContext context) =>
        WriteAsync(
            context,
            StatusCodes.Status403Forbidden,
            IdentityProblemCodes.SignInRefused,
            "The sign-in policy refused the login, the app user is disabled, or the tenant is not known or not the "
            + "user's.");

    public static Task WriteAsync(HttpContext context, int status, string code, string detail) =>
        TypedResults.Problem(
            detail: detail,
            statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code }).ExecuteAsync(context);
}
