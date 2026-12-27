using System.Net;
using Banking.Application.Contracts.Customers.Requests;
using Banking.Application.Customers;
using Banking.IntegrationTests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Customers;

[Trait("Category", "slow")]
public sealed class SettingTheSanctionsApiKey(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private const string Route = "/api/banking/settings/sanctions/api-key";

    [Fact]
    public async Task The_screening_sends_the_key()
    {
        var key = ConfigurationPath.Combine(SanctionsSettings.Section, nameof(SanctionsSettings.ApiKey));
        api.Services.GetRequiredService<IConfiguration>()[key] = "key-of-the-bank";
        using var teller = api.Teller();

        using var response = await teller.PostAsync(
            "/api/banking/customers",
            new RegisterCustomerRequest { Name = "Ada Lovelace" });

        await response.AssertCreatedAsync();
        Assert.Equal("key-of-the-bank", api.Sanctions.ApiKey);
    }

    [Fact]
    public async Task A_host_without_the_settings_module_refuses_a_new_key()
    {
        using var admin = api.Teller();

        using var response = await admin.PutAsJsonAsync(
            Route,
            new SetSanctionsApiKeyRequest { ApiKey = "new" },
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "settings.not-changeable");
    }

    [Fact]
    public async Task An_empty_key_is_refused()
    {
        using var admin = api.Teller();

        using var response = await admin.PutAsJsonAsync(
            Route,
            new SetSanctionsApiKeyRequest { ApiKey = string.Empty },
            TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
    }
}
