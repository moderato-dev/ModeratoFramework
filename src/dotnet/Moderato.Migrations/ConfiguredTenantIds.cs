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
        var tenants = configuration.GetSection(Section).GetChildren()
            .Select(tenant => (Slug: tenant["Slug"] ?? string.Empty, Id: IdOf(tenant["Id"])))
            .Where(tenant => tenant.Slug.Length > 0)
            .ToArray();
        ThrowIfDouble(tenants);

        Ambient.Value = tenants.Where(tenant => tenant.Id is not null)
            .ToDictionary(tenant => tenant.Slug, tenant => tenant.Id!.Value, StringComparer.Ordinal);
        return new Reset();
    }

    private static Guid? IdOf(string? text) => Guid.TryParse(text, out var id) && id != Guid.Empty ? id : null;

    // The host refuses these too, but it starts after the Migrator: two tenants would already be one.
    private static void ThrowIfDouble((string Slug, Guid? Id)[] tenants)
    {
        string[] problems =
        [
            .. tenants.Where(tenant => tenant.Id is not null).GroupBy(tenant => tenant.Id)
                .Where(group => group.Count() > 1)
                .Select(group => $"{Section}: id '{group.Key}' is used by more than one tenant "
                    + $"({string.Join(", ", group.Select(tenant => $"'{tenant.Slug}'"))}); give each its own GUID."),
            .. tenants.GroupBy(tenant => tenant.Slug, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => $"{Section}: slug '{group.Key}' is used by more than one tenant."),
        ];
        if (problems.Length > 0)
            throw new InvalidOperationException(string.Join(" ", problems));
    }

    private sealed class Reset : IDisposable
    {
        public void Dispose() => Ambient.Value = null;
    }
}
