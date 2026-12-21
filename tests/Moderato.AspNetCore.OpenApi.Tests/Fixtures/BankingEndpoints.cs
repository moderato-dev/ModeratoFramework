using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures;

public sealed class OpenAccountEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers/{customerId}/accounts", Handle)
           .WithName("OpenAccount")
           .WithSummary("Opens a new bank account for a customer.")
           .Produces<OpenAccountResponse>(StatusCodes.Status201Created)
           .ProducesValidationProblem()
           .ProducesProblem(404).ProducesProblem(409).ProducesProblem(422);

    private static Created<OpenAccountResponse> Handle(CustomerId customerId, OpenAccountRequest request) =>
        TypedResults.Created(
            "/banking/accounts/1",
            new OpenAccountResponse
            {
                AccountId = new AccountId(Guid.Empty),
                CustomerId = customerId,
                ReceiptNumber = "17"
            });
}

public sealed class EligibleCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account", Handle)
           .WithName("EligibleCustomersForAccount");

    private static Ok<PagedResult<CustomerLookupItem>> Handle(EligibleCustomersQuery query) =>
        TypedResults.Ok(PagedResult.Create<CustomerLookupItem>([], query, totalItems: 0));
}

public sealed class ListCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customers", Handle)
           .WithName("ListCustomers");

    private static Ok<PagedResult<CustomerLookupItem>> Handle([AsParameters] EligibleCustomersQuery query) =>
        TypedResults.Ok(PagedResult.Create<CustomerLookupItem>([], query, totalItems: 0));
}

public sealed class GetTicketEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/branches/{branch}/tickets/{code}", Handle)
           .WithName("GetTicket")
           .ProducesProblem(404);

    private static Ok<TicketResponse> Handle(BranchNumber branch, TicketCode code, AccountId? account) =>
        TypedResults.Ok(new TicketResponse { Code = code, Note = $"{branch} {account}" });
}
