using System.Net;
using Banking.Application.Accounts;
using Banking.Application.Contracts;
using Banking.Application.Contracts.Accounts;
using Banking.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Testing.Integration;

namespace Banking.IntegrationTests.Accounts;

[Trait("Category", "slow")]
public sealed class ChangingAccountLimits(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private const string Route = "/api/banking/settings/account-limits";
    private const string PlatformRoute = "/api/banking/platform/settings/account-limits";

    private static readonly ChangeAccountLimitsRequest Lower = new() { MaxAccountsPerCustomer = 1 };

    [Theory]
    [InlineData(Route)]
    [InlineData(PlatformRoute)]
    public async Task A_host_without_the_settings_module_keeps_the_values_of_code_and_configuration(string route)
    {
        using var admin = api.Teller();

        using var response = await admin.PutAsJsonAsync(route, Lower, TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "settings.not-changeable");
        var maximum = await api.InTenantAsync(
            BankingApi.Acme,
            services => Task.FromResult(
                services.GetRequiredService<IOptionsSnapshot<AccountLimitSettings>>().Value.MaxAccountsPerCustomer));
        Assert.Equal(5, maximum);
    }

    [Fact]
    public async Task The_tenant_permission_does_not_change_the_platform()
    {
        using var admin = api.Client(BankingApi.Acme, "admin-1", BankingPermissions.SettingsManageTenant);

        using var response = await admin.PutAsJsonAsync(PlatformRoute, Lower, TestContext.Current.CancellationToken);

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }
}
