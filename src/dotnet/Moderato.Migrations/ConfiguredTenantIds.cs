using Microsoft.Extensions.Configuration;

namespace Moderato.Migrations;

// Slug → id of the Migrator's configured tenants. Ambient: a module's MigrateUp(connectionString, loggerFactory), app
// code, stands between the Migrator and the migration.
internal static class ConfiguredTenantIds
{
    public const string Section = "Moderato:MultiTenancy:Tenants";

    private static readonly AsyncLocal<IReadOnlyDictionary<string, Guid>?> Ambient = new();

    public static IReadOnlyDictionary<string, Guid> Current => Ambient.Value ?? new Dictionary<string, Guid>();

    public static IDisposable Use(IConfiguration configuration)
    {
        var tenants = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var tenant in configuration.GetSection(Section).GetChildren())
        {
            if (tenant["Slug"] is { Length: > 0 } slug && Guid.TryParse(tenant["Id"], out var id) && id != Guid.Empty)
                tenants[slug] = id;
        }

        Ambient.Value = tenants;
        return new Reset();
    }

    private sealed class Reset : IDisposable
    {
        public void Dispose() => Ambient.Value = null;
    }
}
