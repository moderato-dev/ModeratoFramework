using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.AuthorizationServer;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class AuthorizationServerOptionsValidator(
    IServiceProviderIsService services,
    PermissionGroups groups,
    PersonalKeyGroups keyGroups,
    IOptions<PermissionOptions> permissions
) : IValidateOptions<AuthorizationServerOptions>
{
    private const string Section = AuthorizationServerDefaults.SectionName;

    public ValidateOptionsResult Validate(string? name, AuthorizationServerOptions options)
    {
        var failures = new List<string>();
        if (!services.IsService(typeof(ISignInPipeline)) || !services.IsService(typeof(IAppUserStore)))
        {
            failures.Add(
                "The authorization server needs the app's sign-in and app users: add builder.AddModeratoBff() and "
                + "builder.AddModeratoIdentity().");
        }

        if (!options.HasCertificates)
        {
            failures.Add(
                "The authorization server has no certificates for its tokens. Choose where they come from: "
                + "AddAuthorizationServerModule(server => server.UseKeyVaultCertificates(...)) (package "
                + "Moderato.Modules.AuthorizationServer.KeyVault) or server.UseCertificates(...). Only Development "
                + "and Testing work without.");
        }

        if (options.RememberTokenCheckFor is null)
        {
            failures.Add(
                $"{Section}:{nameof(options.RememberTokenCheckFor)} is required: how long the user and "
                + "permissions of a token may be remembered, so the longest time a lost role goes on. 00:00:00 checks "
                + "every call.");
        }

        if (options.RememberTokenCheckFor < TimeSpan.Zero)
            failures.Add($"{Section}:{nameof(options.RememberTokenCheckFor)} cannot be negative.");

        var registration = options.SelfRegistration;
        if (registration.PermitLimit < 1
            || registration.Window <= TimeSpan.Zero
            || registration.RemoveUnusedAfter <= TimeSpan.Zero)
            failures.Add($"{Section}:{nameof(options.SelfRegistration)}: every value must be positive.");

        if (options.PersonalKeyMaximumLifetime <= TimeSpan.Zero)
            failures.Add($"{Section}:{nameof(options.PersonalKeyMaximumLifetime)} must be positive.");

        failures.AddRange(LifetimeFailures(options));
        failures.AddRange(groups.Failures(permissions.Value));
        failures.AddRange(keyGroups.Names.Where(name => !groups.Names.Contains(name)).Select(
            name => $"AllowPersonalKeys names the permission group '{name}': add it with AddPermissionGroup."));
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> LifetimeFailures(AuthorizationServerOptions options)
    {
        const string app = $"{Section}:{nameof(options.MaximumLifetimes)}";
        if (options.MaximumLifetimes.AccessToken is null)
            yield return $"{app}:{nameof(MaximumTokenLifetimes.AccessToken)} is required.";

        if (options.MaximumLifetimes.RefreshToken is null)
            yield return $"{app}:{nameof(MaximumTokenLifetimes.RefreshToken)} is required.";

        if (options.MaximumLifetimes.UnusedRefreshToken is null)
            yield return $"{app}:{nameof(MaximumTokenLifetimes.UnusedRefreshToken)} is required.";

        foreach (var tenant in options.TenantMaximumLifetimes.Keys.Where(tenant => !IsTenantId(tenant)))
            yield return $"{Section}:{nameof(options.TenantMaximumLifetimes)}: '{tenant}' is not a tenant ID.";

        foreach (var (tenant, limits) in options.TenantPersonalKeys)
        {
            if (!IsTenantId(tenant))
                yield return $"{Section}:{nameof(options.TenantPersonalKeys)}: '{tenant}' is not a tenant ID.";

            if (limits.MaximumLifetime <= TimeSpan.Zero)
                yield return $"{Section}:{nameof(options.TenantPersonalKeys)}:{tenant}: the lifetime must be positive.";
        }

        var levels = options.TenantMaximumLifetimes
            .Select(tenant => ($"{nameof(options.TenantMaximumLifetimes)}:{tenant.Key}", tenant.Value))
            .Prepend((nameof(options.PlatformMaximumLifetimes), options.PlatformMaximumLifetimes))
            .Prepend((nameof(options.MaximumLifetimes), options.MaximumLifetimes));
        foreach (var (level, lifetimes) in levels)
        {
            if (lifetimes.AccessToken <= TimeSpan.Zero
                || lifetimes.RefreshToken <= TimeSpan.Zero
                || lifetimes.UnusedRefreshToken <= TimeSpan.Zero)
                yield return $"{Section}:{level}: a maximum lifetime must be positive.";
        }
    }

    private static bool IsTenantId(string text) =>
        TenantId.TryParse(text, null, out var id)
        && string.Equals(id.ToString(), text, StringComparison.OrdinalIgnoreCase);
}
