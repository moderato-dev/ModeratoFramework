using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Events;

/// <summary>The roles of an app user changed.</summary>
/// <param name="AppUserId">The app user id, the session's <c>sub</c>.</param>
/// <param name="Roles">All roles after the change, sorted.</param>
public sealed record AppUserRolesChangedIntegrationEvent(Guid AppUserId, IReadOnlyList<string> Roles)
    : IIntegrationEvent<AppUserRolesChangedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "identity.app-user-roles-changed.v1";
}
