using Banking.Application.Contracts;
using Banking.Application.Contracts.Customers;
using Banking.Application.Customers.RegisterCustomer;
using Banking.Domain.Shared.Customers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Auditing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Idempotency;
using Moderato.AspNetCore.ProblemDetails;

namespace Banking.Api.Customers.RegisterCustomer;

/// <summary><c>POST /banking/customers</c>: registers a customer after the sanctions screening.</summary>
public sealed class RegisterCustomerEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers", HandleAsync)
           .WithName("RegisterCustomer")
           .WithSummary("Registers a customer after the sanctions screening.")
           .RequireAuthorization(BankingPermissions.CustomersRegister)
           .RequireIdempotencyKey()
           .Audited("audit.customers.registered")
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> HandleAsync(
        RegisterCustomerRequest request, RegisterCustomerHandler handler, IProblemFactory problems, CancellationToken cancellationToken) =>
        (await handler.HandleAsync(request, cancellationToken)).Match(
            ok => TypedResults.Created($"/banking/customers/{ok.CustomerId}", ok),
            error => error switch
            {
                InvalidCustomerNameError e => problems.Validation(e, nameof(RegisterCustomerRequest.Name)),
                CustomerSanctionedError e => problems.Create(e, StatusCodes.Status422UnprocessableEntity),
            });
}
