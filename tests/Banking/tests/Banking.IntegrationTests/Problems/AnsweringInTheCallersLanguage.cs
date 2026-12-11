using System.Net;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.IntegrationTests.Fixtures;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Problems;

/// <summary>
/// Request localization runs before every middleware that writes a problem (tenant resolution, idempotency), not only before
/// the endpoints: the culture is an AsyncLocal, set for what runs inside it.
/// </summary>
[Trait("Category", "slow")]
public sealed class AnsweringInTheCallersLanguage(BankingApi api) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_tenant_resolution_answers_an_unknown_tenant_in_Dutch()
    {
        using var client = api.Client("initech", "teller-1", BankingPermissions.AccountsRead);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");

        using var response = await client.GetAsync(new Uri($"/banking/accounts/{Guid.CreateVersion7()}", UriKind.Relative), Cancellation);

        var problem = await response.AssertProblemAsync(HttpStatusCode.Forbidden, "tenancy.tenant-unknown");
        Assert.Equal("De tenant van dit verzoek is onbekend.", problem.Detail);
    }

    [Fact]
    public async Task The_idempotency_middleware_asks_for_the_missing_key_in_Dutch()
    {
        using var teller = api.Teller();
        teller.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-BE");

        using var response = await teller.SendAsync(HttpMethod.Post, $"/banking/accounts/{Guid.CreateVersion7()}/deposits", new MoneyRequest { Amount = 1m });

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, "idempotency.key-missing");
        Assert.Equal("Dit verzoek vereist een Idempotency-Key-header.", problem.Detail);
    }
}
