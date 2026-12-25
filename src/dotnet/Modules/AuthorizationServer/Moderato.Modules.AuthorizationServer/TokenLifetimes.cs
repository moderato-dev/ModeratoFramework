using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.AuthorizationServer;

// ADR-0066: app → platform → tenant, a lower level can only shorten.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class TokenLifetimes(
    IOptionsMonitor<AuthorizationServerOptions> options
)
{
    public (TimeSpan AccessToken, TimeSpan RefreshToken, TimeSpan UnusedRefreshToken) MaximumFor(string? tenantId)
    {
        var settings = options.CurrentValue;
        List<MaximumTokenLifetimes> levels = [settings.MaximumLifetimes, settings.PlatformMaximumLifetimes];
        if (tenantId is not null && settings.TenantMaximumLifetimes.TryGetValue(tenantId, out var tenant))
            levels.Add(tenant);

        return (
            levels.Min(level => level.AccessToken)!.Value,
            levels.Min(level => level.RefreshToken)!.Value,
            levels.Min(level => level.UnusedRefreshToken)!.Value);
    }
}
