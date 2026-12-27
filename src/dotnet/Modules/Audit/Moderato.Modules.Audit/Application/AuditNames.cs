using Moderato.Context;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Audit.Application;

// Records store IDs only; names are of today and optional: an app without units or its own users has none.
internal sealed class AuditNames(
    IUserNames? users,
    IUnitTree? units
)
{
    private const int MaxOptions = 20;

    public bool HasUsers => users is not null;

    public async Task<IReadOnlyList<AuditRecordItem>> AddToAsync(
        IReadOnlyList<AuditRecordItem> records,
        CancellationToken cancellationToken)
    {
        var userIds = records
            .SelectMany(record => new[] { record.UserId, record.TriggeredByUserId, record.ActingForUserId })
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        var names = users is null || userIds.Count == 0
            ? new Dictionary<string, string>()
            : await users.FindAsync(userIds, cancellationToken).ConfigureAwait(false);
        var tree = await GetTreeAsync(cancellationToken).ConfigureAwait(false);

        return
        [
            .. records.Select(record => record with
            {
                UserName = UserNameOf(record.UserId),
                TriggeredByUserName = UserNameOf(record.TriggeredByUserId),
                ActingForUserName = UserNameOf(record.ActingForUserId),
                UnitName = record.UnitId is { } unit ? UnitNameOf(tree, UnitId.From(unit)) : null,
            }),
        ];

        string? UserNameOf(string? userId) => userId is null ? null : names.GetValueOrDefault(userId);
    }

    public async Task<bool> HasUnitsAsync(CancellationToken cancellationToken) =>
        (await GetTreeAsync(cancellationToken).ConfigureAwait(false)).Units.Count > 0;

    // Both searches also find an ID: the screen has only that in its address.
    public async Task<AuditFilterOptions> SearchUnitsAsync(
        AuditRights rights,
        string search,
        CancellationToken cancellationToken)
    {
        var tree = await GetTreeAsync(cancellationToken).ConfigureAwait(false);
        var visible = rights.Granted.SelectMany(right => right.Units ?? new HashSet<Guid>()).ToHashSet();
        return FirstOf(tree.Units
            .Where(unit => rights.IsForWholeTenant || visible.Contains(unit.Id.Value))
            .Select(unit => new AuditFilterOption
            {
                Id = unit.Id.Value.ToString(),
                Name = UnitNameOf(tree, unit.Id) ?? unit.Name,
            })
            .Where(unit => unit.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || string.Equals(unit.Id, search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(unit => unit.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(unit => unit.Id, StringComparer.Ordinal)
            .Take(MaxOptions + 1));
    }

    // A right in some units only does not show who else is in the tenant.
    public async Task<AuditFilterOptions> SearchUsersAsync(
        AuditRights rights,
        string search,
        CancellationToken cancellationToken)
    {
        if (users is null || !rights.IsForWholeTenant)
            return FirstOf([]);

        var byId = await users.FindAsync([search], cancellationToken).ConfigureAwait(false);
        return FirstOf(byId.TryGetValue(search, out var name)
            ? [new AuditFilterOption { Id = search, Name = name }]
            : (await users.SearchAsync(search, MaxOptions + 1, cancellationToken).ConfigureAwait(false))
                .Select(user => new AuditFilterOption { Id = user.UserId, Name = user.Name }));
    }

    private static AuditFilterOptions FirstOf(IEnumerable<AuditFilterOption> found)
    {
        var options = found.ToList();
        return new AuditFilterOptions { Items = [.. options.Take(MaxOptions)], HasMore = options.Count > MaxOptions };
    }

    private static string? UnitNameOf(UnitTree tree, UnitId id) =>
        tree.WithAbove(id) is { Count: > 0 } path
            ? string.Join(" / ", path.Reverse().Select(unit => unit.Name))
            : null;

    private async Task<UnitTree> GetTreeAsync(CancellationToken cancellationToken) =>
        units is null ? UnitTree.Empty : await units.GetAsync(cancellationToken).ConfigureAwait(false);
}
