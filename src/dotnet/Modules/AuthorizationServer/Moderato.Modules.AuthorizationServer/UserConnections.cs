using System.Diagnostics.CodeAnalysis;
using Moderato.AspNetCore.Identity;
using OpenIddict.Abstractions;

namespace Moderato.Modules.AuthorizationServer;

/// <summary>The clients that are connected to the app as a user.</summary>
public interface IUserConnections
{
    /// <summary>Ends every connection of a user, access and refresh tokens. Call it when the app blocks a user: a
    /// blocked user is refused anyway, this keeps the old connections closed when the user is unblocked
    /// later.</summary>
    Task EndAllAsync(AppUserId user, CancellationToken ct);
}

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class UserConnections(
    IOpenIddictAuthorizationManager authorizations,
    IOpenIddictTokenManager tokens
) : IUserConnections
{
    public async Task EndAllAsync(AppUserId user, CancellationToken ct)
    {
        await authorizations.RevokeBySubjectAsync(user.ToString(), ct);
        await tokens.RevokeBySubjectAsync(user.ToString(), ct);
    }
}
