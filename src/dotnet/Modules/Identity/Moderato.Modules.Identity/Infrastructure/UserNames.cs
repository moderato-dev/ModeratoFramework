using Microsoft.EntityFrameworkCore;
using Moderato.Context;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UserNames(
    IdentityModuleDbContext db
) : IUserNames
{
    public async ValueTask<IReadOnlyDictionary<string, string>> FindAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken)
    {
        var ids = userIds.Select(id => Guid.TryParse(id, out var guid) ? guid : (Guid?)null)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        if (ids.Count == 0)
            return new Dictionary<string, string>();

        return await db.Users.AsNoTracking()
            .Where(user => ids.Contains(user.Id))
            .Select(user => new { user.Id, user.DisplayName })
            .ToDictionaryAsync(
                user => user.Id.ToString(),
                user => user.DisplayName,
                StringComparer.OrdinalIgnoreCase,
                cancellationToken);
    }

    public async ValueTask<IReadOnlyList<UserName>> SearchAsync(
        string search,
        int maxCount,
        CancellationToken cancellationToken)
    {
        var found = await db.Users.AsNoTracking()
            .Where(user => user.MergedIntoId == null && user.DisplayName.Contains(search))
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .Take(maxCount)
            .Select(user => new { user.Id, user.DisplayName })
            .ToListAsync(cancellationToken);

        // Not in the query: SQL Server writes a GUID in capitals, and user IDs are compared as text.
        return [.. found.Select(user => new UserName(user.Id.ToString(), user.DisplayName))];
    }
}
