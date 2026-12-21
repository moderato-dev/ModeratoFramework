using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Moderato.Contracts;

namespace Moderato.AspNetCore.Endpoints.Tests.Fixtures;

// Endpoints in the shape the skill prescribes: one class per use case, a static Map, a private handler.
public sealed class GetCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customers/{customerId}", Handle)
           .WithName("GetCustomer")
           .RequireAuthorization(BankingPermissions.AccountsRead);

    private static Ok<CustomerResponse> Handle(CustomerId customerId) =>
        TypedResults.Ok(new CustomerResponse { CustomerId = customerId, Name = "Jan Janssens" });
}

// The Location comes from the route name: the module does not know the prefix the host mounts it at.
public sealed class RegisterCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/customers", Handle)
           .WithName("RegisterCustomer")
           .RequireAuthorization(BankingPermissions.AccountsOpen);

    private static CreatedAtRoute<CustomerResponse> Handle() =>
        TypedResults.CreatedAtRoute(
            new CustomerResponse { CustomerId = new CustomerId(42), Name = "Jan Janssens" },
            "GetCustomer",
            new { customerId = new CustomerId(42) });
}

public sealed class RenameCustomerEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/customers", Handle)
           .WithName("RenameCustomer")
           .RequireAuthorization(BankingPermissions.AccountsOpen);

    private static Ok<RenameCustomerRequest> Handle(RenameCustomerRequest request) => TypedResults.Ok(request);
}

public sealed class EligibleCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapQuery("/customers/eligible-for-account", Handle)
           .WithName("EligibleCustomersForAccount");

    private static Ok<PagedResult<string>> Handle(EligibleCustomersQuery query) =>
        TypedResults.Ok(PagedResult.Create<string>([query.Search ?? "all"], query, totalItems: 1));
}

public sealed class ListCustomersEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customers", Handle)
           .WithName("ListCustomers");

    private static Ok<EligibleCustomersQuery> Handle([AsParameters] EligibleCustomersQuery query) =>
        TypedResults.Ok(query);
}

public sealed class CustomerNamesEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/customer-names", Handle)
           .WithName("CustomerNames");

    private static readonly string[] Names = ["Jan"];

    private static Ok<string[]> Handle() => TypedResults.Ok(Names);
}

public sealed class PingEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => app.MapGet("/ping", () => TypedResults.Ok());
}

public sealed class PongEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) => app.MapGet("/pong", () => TypedResults.Ok());
}
