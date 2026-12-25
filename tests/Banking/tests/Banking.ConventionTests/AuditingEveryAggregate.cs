using Banking.Domain.Accounts;
using Banking.Infrastructure.Database;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.Testing.Architecture;

namespace Banking.ConventionTests;

// <snippet:audited-aggregates>
public sealed class AuditingEveryAggregate(
    BankingHost host
) : IClassFixture<BankingHost>
{
    [Fact]
    public void Every_aggregate_has_an_audit_configuration() =>
        ModuleConventions.For(module => module.Domain(typeof(Account).Assembly))
            .EveryAggregateHasAuditConfiguration(
                EntityFrameworkAuditing.AuditedTypes<BankingDbContext>(host.Services));
}
// </snippet:audited-aggregates>
