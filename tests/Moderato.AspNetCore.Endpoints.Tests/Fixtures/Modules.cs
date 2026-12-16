using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.StronglyTypedValues;
using Moderato.Modularity;

namespace Moderato.AspNetCore.Endpoints.Tests.Fixtures;

public sealed class BankingModule : IModule, IModuleWithEndpoints
{
    public string Name => "banking";

    public void Install(IServiceCollection services, IConfiguration configuration) => services
        .AddStronglyTypedValues(TestsStronglyTypedValues.Catalog)
        .AddPermissions(BankingPermissions.All);

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<GetCustomerEndpoint>()
        .Map<RegisterCustomerEndpoint>()
        .Map<RenameCustomerEndpoint>()
        .Map<EligibleCustomersEndpoint>()
        .Map<ListCustomersEndpoint>()
        .Map<CustomerNamesEndpoint>();
}

public sealed class CustomerCareModule : IModule, IModuleWithEndpoints
{
    public string Name => "customerCare";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet("/tickets", () => TypedResults.Ok()).WithName("ListTickets");
}

public sealed class PlatformModule : IFrameworkModule, IModuleWithEndpoints
{
    public string Name => "platform";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder app) =>
        app.MapGet("/dead-letters", () => TypedResults.Ok()).WithName("ListDeadLetters");
}

public sealed class ReportingModule : IModule
{
    public string Name => "reporting";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
    }
}
