using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity.Infrastructure;

// On the DbContext, not in the app user store: a change through UserManager publishes too, in the same transaction.
// One instance per DbContext.
internal sealed class AppUserEventsInterceptor(
    IServiceProvider services
) : SaveChangesInterceptor
{
    private List<EntityEntry> _staged = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Stage(eventData.Context!.ChangeTracker);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Stage(eventData.Context!.ChangeTracker);
        return ValueTask.FromResult(result);
    }

    private void Stage(ChangeTracker tracker)
    {
        // The events of a save that failed: this save is its retry and publishes them again.
        foreach (var unsaved in _staged.Where(entry => entry.State == EntityState.Added))
            unsaved.State = EntityState.Detached;
        _staged = [];

        var entries = tracker.Entries().ToList();
        var changes = Changes(entries).ToList();
        if (changes.Count == 0 && !UsersWithChangedRoles(entries).Any())
            return;

        var outbox = services.GetRequiredKeyedService<IOutbox>(IdentityModuleTables.Schema);
        foreach (var publish in changes)
            publish(outbox);
        RecordRoleChanges(entries);

        var known = entries.Select(entry => entry.Entity).ToHashSet(ReferenceEqualityComparer.Instance);
        _staged = [.. tracker.Entries().Where(entry => !known.Contains(entry.Entity))];
    }

    private void RecordRoleChanges(List<EntityEntry> entries)
    {
        foreach (var user in UsersWithChangedRoles(entries))
        {
            services.GetRequiredKeyedService<IAuditRecorder>(IdentityModuleTables.Schema).Record(
                SecurityEventKeys.RolesChanged,
                new Dictionary<string, AuditValue>
                {
                    ["added"] = string.Join(", ", RolesOf(user, entries, EntityState.Added)),
                    ["removed"] = string.Join(", ", RolesOf(user, entries, EntityState.Deleted)),
                },
                AuditCategory.Security,
                new AuditSubject(SecurityEventRecorder.UserEntityType, user.ToString()));
        }
    }

    private static IEnumerable<Action<IOutbox>> Changes(List<EntityEntry> entries)
    {
        foreach (var user in Of<IdentityModuleUser>(entries, EntityState.Added))
            yield return Event(user.Id, new AppUserCreatedIntegrationEvent(user.Id));

        foreach (var login in Of<IdentityUserLogin<Guid>>(entries, EntityState.Added))
            yield return Event(login.UserId, new LoginAddedIntegrationEvent(login.UserId, login.LoginProvider));

        foreach (var login in Of<IdentityUserLogin<Guid>>(entries, EntityState.Deleted))
            yield return Event(login.UserId, new LoginRemovedIntegrationEvent(login.UserId, login.LoginProvider));

        // Who changes roles loads all roles of that user for the same level, so the tracked ones are all of them. The
        // event lists the roles of the tenant (or the app), not those on a unit.
        var rows = entries.Where(entry => entry.Entity is not AppUserRoleRow { UnitId: not null }).ToList();
        foreach (var user in UsersWithChangedRoles(rows))
        {
            var roles = RolesOf(user, rows, EntityState.Added, EntityState.Unchanged);
            yield return Event(user, new AppUserRolesChangedIntegrationEvent(user, roles));
        }
    }

    private static IEnumerable<Guid> UsersWithChangedRoles(List<EntityEntry> entries) =>
        Of<AppUserRoleRow>(entries, EntityState.Added)
            .Concat(Of<AppUserRoleRow>(entries, EntityState.Deleted))
            .Select(role => role.UserId)
            .Distinct();

    private static string[] RolesOf(Guid user, List<EntityEntry> entries, params EntityState[] states) =>
        [
            .. states.SelectMany(state => Of<AppUserRoleRow>(entries, state))
                .Where(role => role.UserId == user)
                .Select(role => role.UnitId is { } unit ? $"{role.Role}@{unit}" : role.Role)
                .Order(StringComparer.Ordinal),
        ];

    private static IEnumerable<TRow> Of<TRow>(List<EntityEntry> entries, EntityState state)
        where TRow : class =>
        entries.Where(entry => entry.State == state).Select(entry => entry.Entity).OfType<TRow>();

    private static Action<IOutbox> Event<TEvent>(Guid user, TEvent integrationEvent)
        where TEvent : class, IIntegrationEvent =>
        outbox => outbox.Publish(integrationEvent, partitionKey: user.ToString());
}
