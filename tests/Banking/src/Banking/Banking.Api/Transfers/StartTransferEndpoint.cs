using Banking.Application.Contracts.Transfers.Requests;
using Banking.Application.Contracts;
using Banking.Application.Transfers;
using Banking.Domain.Shared.Accounts.Errors;
using Banking.Domain.Shared.Transfers.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;

namespace Banking.Api.Transfers;

public sealed class StartTransferEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/transfers",
            ([FromBody] StartTransferRequest request, [FromServices] StartTransferHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetTransfer",
                    ok => new { transferId = ok.TransferId },
                    error => error switch
                    {
                        AccountErrors.InvalidAmount e => Problems.Validation(e, nameof(StartTransferRequest.Amount)),
                        TransferErrors.SameAccount e =>
                            Problems.Validation(e, nameof(StartTransferRequest.ToAccountId)),
                        _ => Problems.From(error),
                    }))
           .WithName("StartTransfer")
           .WithSummary("Starts a transfer between two accounts.")
           .RequireAuthorization(BankingPermissions.AccountsTransact)
           .RequireIdempotencyKey()
           .Audited("audit.transfers.started", (StartTransferRequest request) => new() { ["amount"] = request.Amount })
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status404NotFound);
}
