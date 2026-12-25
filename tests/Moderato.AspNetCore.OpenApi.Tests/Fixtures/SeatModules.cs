using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Modularity;

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures.Catalog
{
    public sealed class CatalogModule : IModule, IModuleWithEndpoints
    {
        public string Name => "catalog";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void MapEndpoints(IEndpointRouteBuilder app)
        {
            app.MapGet("/seats/{id}", (int id) => TypedResults.Ok(new Seat(id)))
                .ProducesProblem(StatusCodes.Status404NotFound);
            app.MapGet("/seats", () => TypedResults.Ok(new PagedResult<Seat>([new Seat(1)], 1, 25, 1)));
        }
    }
}

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures.Reservations
{
    public sealed class ReservationsModule : IModule, IModuleWithEndpoints
    {
        public string Name => "seatReservations";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }

        public void MapEndpoints(IEndpointRouteBuilder app) =>
            app.MapGet("/seats/{id}", (int id) => TypedResults.Ok(new Seat(id, IsHeld: false)));
    }
}
