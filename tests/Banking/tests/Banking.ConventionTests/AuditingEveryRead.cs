using Banking.Application.Contracts.Accounts.Responses;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.AspNetCore;

namespace Banking.ConventionTests;

public sealed class AuditingEveryRead(
    BankingHost host
) : IClassFixture<BankingHost>
{
    // Every response type of an entity the policy audits at Reads: module and entity type.
    private static readonly Dictionary<Type, (string Module, string Entity)> EntityTypes = new()
    {
        [typeof(AccountResponse)] = ("banking", "account"),
    };

    [Fact]
    public void Every_endpoint_that_returns_a_read_audited_entity_is_mapped_with_AuditedRead() =>
        Assert.Empty(AuditedReadConvention.FindUnaudited(
            host.Services.GetRequiredService<EndpointDataSource>().Endpoints,
            host.Services.GetRequiredService<IAuditPolicy>(),
            EntityTypes));
}
