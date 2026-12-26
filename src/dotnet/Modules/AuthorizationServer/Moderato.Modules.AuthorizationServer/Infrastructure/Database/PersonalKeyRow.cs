using Moderato.Modules.AuthorizationServer;
using Moderato.Units.Primitives;

namespace Moderato.Modules.AuthorizationServer.Infrastructure.Database;

// One personal key. Only the hash of the secret is kept.
// Tenants, Units and Groups: names (unit IDs in form D) separated by spaces.
internal sealed class PersonalKeyRow
{
    public const int NameMaxLength = 100;
    public const int UserIdMaxLength = 100;
    public const int SchemeMaxLength = 100;
    public const int HashLength = 32;
    public const int PrefixMaxLength = 20;

    public Guid Id { get; set; }

    public string UserId { get; set; } = "";

    // The sign-in scheme of the session the key was made in: a role source asks for it.
    public string Scheme { get; set; } = "";

    public string Name { get; set; } = "";

    // The start of the secret, shown in the list.
    public string Prefix { get; set; } = "";

    public string Groups { get; set; } = "";

    public string Tenants { get; set; } = "";

    public string Units { get; set; } = "";

    public byte[] SecretHash { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    // When the key last worked; kept up to date at most once a minute.
    public DateTimeOffset? LastUsedAt { get; set; }

    public string[] GroupNames => Groups.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public UnitId[] UnitIds =>
        [.. Units.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(unit => UnitId.From(Guid.ParseExact(unit, "D")))];

    public string[] TenantIds => Tenants.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}
