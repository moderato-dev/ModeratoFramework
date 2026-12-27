using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Events;

/// <summary>An app user was created: at the first sign-in of an unknown login, or by the app.</summary>
/// <param name="AppUserId">The app user id, the session's <c>sub</c>.</param>
public sealed record AppUserCreatedIntegrationEvent(Guid AppUserId)
    : IIntegrationEvent<AppUserCreatedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "identity.app-user-created.v1";
}
