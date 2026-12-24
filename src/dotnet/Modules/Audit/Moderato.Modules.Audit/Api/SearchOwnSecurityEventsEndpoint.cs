using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Context;
using Moderato.Contracts;
using Moderato.Modules.Audit.Application;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.Modules.Audit.Api;

internal sealed class SearchOwnSecurityEventsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/security-events/own", HandleAsync)
           .WithName("SearchOwnSecurityEvents")
           .RequireAuthorization()
           .SkipTenantResolution();

    // A signed-in caller without a user ID (a client token) has no account, so no events.
    private static async Task<Ok<PagedResult<AuditRecordItem>>> HandleAsync(
        [FromBody] AuditRecordsQuery query,
        [FromServices] IAuditRecordReadStore records,
        [FromServices] ICurrentUser user,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(user.UserId is { } userId
            ? await records.SearchOwnSecurityAsync(query, userId, cancellationToken).ConfigureAwait(false)
            : PagedResult.Create<AuditRecordItem>([], query, 0));
}
