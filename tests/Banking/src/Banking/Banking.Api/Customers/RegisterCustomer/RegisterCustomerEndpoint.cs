using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.RegisterCustomer;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Customers.RegisterCustomer;

/// <summary><c>POST /api/banking/customers</c>: registers a customer after the sanctions screening.</summary>
public sealed class RegisterCustomerEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers",
            ([FromBody] RegisterCustomerRequest request, [FromServices] RegisterCustomerHandler handler,
             CancellationToken cancellationToken) =>
                handler.HandleAsync(request, cancellationToken).ToCreated(
                    "GetCustomer",
                    ok => new { customerId = ok.CustomerId },
                    error => error switch
                    {
                        InvalidCustomerNameError e => Problems.Validation(e, nameof(RegisterCustomerRequest.Name)),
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
