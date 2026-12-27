using Banking.Application.Contracts.Customers.Requests;
using Banking.Application.Contracts;
using Banking.Application.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;

namespace Banking.Api.Customers;

public sealed class SetSanctionsApiKeyEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/settings/sanctions/api-key",
            (
                [FromBody] SetSanctionsApiKeyRequest request,
                [FromServices] SetSanctionsApiKeyHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToNoContent(error => Problems.From(error)))
           .WithName("SetSanctionsApiKey")
           .WithSummary("Sets or replaces this tenant's key for the sanctions screening.")
           .RequireAuthorization(BankingPermissions.SettingsManageTenant)
           .Audited("audit.sanctions.api-key-set")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
