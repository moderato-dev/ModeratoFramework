using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Events;

/// <summary>An app user got a login, the first one included.</summary>
/// <param name="AppUserId">The app user id, the session's <c>sub</c>.</param>
/// <param name="LoginProvider">The scheme and issuer of the login; never its key.</param>
public sealed record LoginAddedIntegrationEvent(Guid AppUserId, string LoginProvider)
    : IIntegrationEvent<LoginAddedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "identity.login-added.v1";
}
