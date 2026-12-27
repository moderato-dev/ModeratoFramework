using Catalog.Application.Contracts.Halls.Responses;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.AspNetCore;

namespace Ticketing.ConventionTests;

public sealed class AuditingEveryCatalogRead(
    AppHost host
) : IClassFixture<AppHost>
{
    private static readonly Dictionary<Type, (string Module, string Entity)> EntityTypes = new()
    {
        [typeof(HallResponse)] = (Catalog.Domain.Shared.CatalogNames.Module, "hall"),
    };

    [Fact]
    public void Every_endpoint_that_returns_a_read_audited_entity_is_mapped_with_AuditedRead() =>
        Assert.Empty(AuditedReadConvention.FindUnaudited(
            host.Services.GetRequiredService<EndpointDataSource>().Endpoints,
            host.Services.GetRequiredService<IAuditPolicy>(),
            EntityTypes));
}
