using Banking.Application.Contracts.Customers.Requests;
using Banking.Application.Contracts;
using Banking.Application.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Idempotency.AspNetCore;

namespace Banking.Api.Customers;

public sealed class RegisterCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers",
            ([FromBody] RegisterCustomerRequest request, [FromServices] RegisterCustomerHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetCustomer",
                    ok => new { customerId = ok.CustomerId },
                    error => error switch
                    {
                        CustomerErrors.InvalidName e => Problems.Validation(e, nameof(RegisterCustomerRequest.Name)),
                        _ => Problems.From(error),
                    }))
           .WithName("RegisterCustomer")
           .WithSummary("Registers a customer after the sanctions screening.")
           .RequireAuthorization(BankingPermissions.CustomersRegister)
           .RequireIdempotencyKey()
           .Audited("audit.customers.registered")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
}
