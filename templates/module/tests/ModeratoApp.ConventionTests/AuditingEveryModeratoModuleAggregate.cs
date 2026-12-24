using System.Reflection;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.Testing.Architecture;
using ModeratoModule.Infrastructure.Database;

namespace ModeratoApp.ConventionTests;

public sealed class AuditingEveryModeratoModuleAggregate(
    AppHost host
) : IClassFixture<AppHost>
{
    [Fact]
    public void Every_aggregate_has_an_audit_configuration() =>
        ModuleConventions.For(module => module.Domain(Assembly.Load("ModeratoModule.Domain")))
            .EveryAggregateHasAuditConfiguration(
                EntityFrameworkAuditing.AuditedTypes<ModeratoModuleDbContext>(host.Services));
}
