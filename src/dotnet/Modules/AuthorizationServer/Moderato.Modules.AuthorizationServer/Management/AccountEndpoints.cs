using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.Contracts;

namespace Moderato.Modules.AuthorizationServer.Management;

// What the signed-in user gave access to. Every tenant: a connection in another one is theirs too.
[SuppressMessage("Performance", "CA1812", Justification = "Mapped by its type.")]
internal sealed class AccountEndpoints : IEndpoint
{
    private const ManagedReach Reach = ManagedReach.OwnAccount;

    public static void Map(IEndpointRouteBuilder app)
    {
        var account = app.MapGroup("/account").SkipTenantResolution();
        account.RequireAuthorization();
        account.MapGetAndHead("/connections",
            async ([AsParameters] PageRequest page, [FromServices] ManageConnections handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(Reach, clientId: null, page, ct)))
               .WithName("ListOwnConnections")
               .WithSummary("Lists the applications that work as the signed-in user, newest first.")
               .Produces<PagedResult<ConnectionItem>>()
               .ProducesValidationProblem();
        account.MapDelete("/connections/{connectionId}",
            async ([FromRoute] Guid connectionId, [FromServices] ManageConnections handler, CancellationToken ct) =>
            {
                await handler.EndAsync(Reach, connectionId, ct);
                return TypedResults.NoContent();
            })
               .WithName("EndOwnConnection")
               .Audited("audit.authorization-server.connection-ended")
               .WithSummary("Ends an own connection: the application loses its access at once.");
        account.MapGetAndHead("/personal-keys",
            async ([AsParameters] PageRequest page, [FromServices] ManagePersonalKeys handler, CancellationToken ct) =>
                TypedResults.Ok(await handler.ListAsync(Reach, page, unit: null, ct)))
               .WithName("ListOwnPersonalKeys")
               .WithSummary("Lists the own personal keys that work, newest first; never a secret.")
               .Produces<PagedResult<PersonalKeyItem>>()
               .ProducesValidationProblem();
        account.MapGetAndHead("/personal-keys/options",
            ([FromServices] ManagePersonalKeys handler, HttpContext http, CancellationToken ct) =>
                handler.OptionsAsync(http.User, ct))
               .WithName("GetOwnPersonalKeyOptions")
               .WithSummary("What the form for a new personal key may offer: groups, longest lifetime, units.")
               .Produces<PersonalKeyOptionsResponse>();
        account.MapPost("/personal-keys",
            async Task<IResult> ([FromBody] CreatePersonalKeyRequest request, [FromServices] ManagePersonalKeys handler,
                   HttpContext http, CancellationToken ct) =>
            {
                try
                {
                    return TypedResults.Ok(await handler.CreateAsync(http.User, request, ct));
                }
                catch (RefusedPersonalKeyException e)
                {
                    return Refused(e, nameof(request.Name));
                }
            })
               .WithName("CreateOwnPersonalKey")
               .Audited("audit.authorization-server.personal-key-created")
               .WithSummary("Makes an own personal key, with the permission groups and units the user picked.")
               .Produces<CreatedPersonalKeyResponse>()
               .ProducesValidationProblem();
        account.MapPost("/personal-keys/{personalKeyId}/duplicate",
            async Task<IResult> ([FromRoute] Guid personalKeyId, [FromBody] DuplicatePersonalKeyRequest request,
                   [FromServices] ManagePersonalKeys handler, HttpContext http, CancellationToken ct) =>
            {
                try
                {
                    return await handler.DuplicateAsync(http.User, personalKeyId, request, ct) is { } copy
                        ? TypedResults.Ok(copy)
                        : TypedResults.NotFound();
                }
                catch (RefusedPersonalKeyException e)
                {
                    return Refused(e, nameof(request.ExpiresAt));
                }
            })
               .WithName("DuplicateOwnPersonalKey")
               .Audited("audit.authorization-server.personal-key-duplicated")
               .WithSummary("Copies an own key with a new secret and expiry; the old key keeps working.")
               .Produces<CreatedPersonalKeyResponse>()
               .ProducesValidationProblem()
               .ProducesProblem(StatusCodes.Status404NotFound);
        account.MapDelete("/personal-keys/{personalKeyId}",
            async ([FromRoute] Guid personalKeyId, [FromServices] ManagePersonalKeys handler, CancellationToken ct) =>
            {
                await handler.RevokeAsync(Reach, personalKeyId, ct);
                return TypedResults.NoContent();
            })
               .WithName("RevokeOwnPersonalKey")
               .Audited("audit.authorization-server.personal-key-revoked")
               .WithSummary("Stops an own personal key for good.");
    }

    private static ValidationProblem Refused(RefusedPersonalKeyException e, string field)
    {
        const string units = nameof(CreatePersonalKeyRequest.UnitIds);
        var refused = string.Equals(e.ParamName, units, StringComparison.OrdinalIgnoreCase) ? units : field;
        return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [refused] = [e.Reason] });
    }
}
