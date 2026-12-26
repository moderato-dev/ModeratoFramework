using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Auditing;
using Moderato.Auditing;

namespace ModeratoApp.ConventionTests;

public sealed class AuditingEveryModeratoModuleRead(
    AppHost host
) : IClassFixture<AppHost>
{
    // Add the response type of each entity the policy audits at Reads:
    // [typeof(OrderResponse)] = (ModeratoModuleNames.Module, "order"),
    private static readonly Dictionary<Type, (string Module, string Entity)> EntityTypes = new()
    {
    };

    [Fact]
    public void Every_endpoint_that_returns_a_read_audited_entity_is_mapped_with_AuditedRead() =>
        Assert.Empty(AuditedReadConvention.FindUnaudited(
            host.Services.GetRequiredService<EndpointDataSource>().Endpoints,
            host.Services.GetRequiredService<IAuditPolicy>(),
            EntityTypes));
}
