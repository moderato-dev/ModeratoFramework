using Moderato.EntityFrameworkCore.Auditing;
using Moderato.Testing.Architecture;
using Payments.Domain.Payments;
using Payments.Infrastructure.Database;

namespace Ticketing.ConventionTests;

public sealed class AuditingEveryPaymentsAggregate(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_aggregate_has_an_audit_configuration() =>
        ModuleConventions.For(module => module.Domain(typeof(Payment).Assembly))
            .EveryAggregateHasAuditConfiguration(
                EntityFrameworkAuditing.AuditedTypes<PaymentsDbContext>(host.Services));
}
