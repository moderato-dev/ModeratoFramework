using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.AspNetCore;
using Payments.Application.Contracts.Payments.Responses;

namespace Ticketing.ConventionTests;

public sealed class AuditingEveryPaymentsRead(
    AppHost host
) : IClassFixture<AppHost>
{
    private static readonly Dictionary<Type, (string Module, string Entity)> EntityTypes = new()
    {
        [typeof(PaymentResponse)] = (Payments.Domain.Shared.PaymentsNames.Module, "payment"),
    };

    [Fact]
    public void Every_endpoint_that_returns_a_read_audited_entity_is_mapped_with_AuditedRead() =>
        Assert.Empty(AuditedReadConvention.FindUnaudited(
            host.Services.GetRequiredService<EndpointDataSource>().Endpoints,
            host.Services.GetRequiredService<IAuditPolicy>(),
            EntityTypes));
}
