using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Events;

/// <summary>An app user lost a login.</summary>
/// <param name="AppUserId">The app user id, the session's <c>sub</c>.</param>
/// <param name="LoginProvider">The scheme and issuer of the login; never its key.</param>
public sealed record LoginRemovedIntegrationEvent(Guid AppUserId, string LoginProvider)
    : IIntegrationEvent<LoginRemovedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "identity.login-removed.v1";
}
