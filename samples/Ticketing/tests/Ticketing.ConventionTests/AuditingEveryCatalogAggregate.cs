using Catalog.Domain.Halls;
using Catalog.Infrastructure.Database;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Testing.Architecture;

namespace Ticketing.ConventionTests;

public sealed class AuditingEveryCatalogAggregate(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_aggregate_has_an_audit_configuration() =>
        ModuleConventions.For(module => module.Domain(typeof(Hall).Assembly))
            .EveryAggregateHasAuditConfiguration(
                EntityFrameworkAuditing.AuditedTypes<CatalogDbContext>(host.Services));
}
