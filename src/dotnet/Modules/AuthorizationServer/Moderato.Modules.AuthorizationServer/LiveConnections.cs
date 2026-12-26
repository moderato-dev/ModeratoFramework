using Moderato.Modules.AuthorizationServer.Infrastructure.Database;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Moderato.Modules.AuthorizationServer;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class LiveConnections(
    AuthorizationServerDbContext database
)
{
    // One lookup by primary key; a token without an authorization has only its own status.
    public Task<bool> IsLiveAsync(Guid tokenId, CancellationToken ct) =>
        database.Set<OpenIddictEntityFrameworkCoreToken<Guid>>().AnyAsync(
            token => token.Id == tokenId
                && token.Status == Statuses.Valid
                && (token.Authorization == null || token.Authorization.Status == Statuses.Valid),
            ct);
}
