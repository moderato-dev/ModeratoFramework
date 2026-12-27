using System.Net;
using Moderato.Contracts;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.Orders.Requests;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.Contracts;
using Reservations.Domain.Shared.Seatings;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.Orders;

[Trait("Category", "slow")]
public sealed class ChangeOrderSettingsOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>,
    IAsyncLifetime
{
    private const string Route = "/api/reservations/settings/orders";
    private const string PlatformRoute = "/api/reservations/platform/settings/orders";

    public async ValueTask InitializeAsync()
    {
        using var acme = TenantAdmin();
        using var globex = TenantAdmin(ReservationsApi.Globex);
        using var platform = PlatformAdmin();
        await ChangePlatformAsync(platform, new());
        await ChangeAsync(acme, null);
        await ChangeAsync(globex, null);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_tenant_admin_lowers_the_seats_per_order_for_the_own_tenant_only()
    {
        var performanceId = await api.OnSaleAsync();
        using var admin = TenantAdmin();
        using var otherAdmin = TenantAdmin(ReservationsApi.Globex);
        using var customer = api.Customer();

        await ChangeAsync(admin, 1);

        using var refused = await customer.HoldAsync(performanceId, "S1", "S2");
        await refused.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "seatings.too-many-seats");
        Assert.Equal(1, (await customer.GetSeatMapAsync(performanceId)).MaxSeatsPerOrder);
        Assert.Equal(SeatingConstants.MaxSeatsPerOrder, await MaximumAsync(otherAdmin));
    }

    [Fact]
    public async Task The_platform_sets_the_default_and_a_tenant_without_a_value_follows_it()
    {
        using var platform = PlatformAdmin();
        using var acme = TenantAdmin();
        using var globex = TenantAdmin(ReservationsApi.Globex);
        await ChangeAsync(acme, 6);

        await ChangePlatformAsync(platform, new() { MaxSeatsPerOrder = 4 });

        Assert.Equal((6, 4), (await MaximumAsync(acme), await MaximumAsync(globex)));
    }

    [Fact]
    public async Task A_tenant_admin_stays_within_the_limit_of_the_platform()
    {
        using var platform = PlatformAdmin();
        using var acme = TenantAdmin();
        await ChangePlatformAsync(platform, new() { HighestMaxSeatsPerOrder = 4 });

        using var refused = await PutAsync(acme, 5);
        await ChangeAsync(acme, 3);

        await refused.AssertStatusAsync(HttpStatusCode.BadRequest);
        var settings = await SettingsAsync(acme);
        Assert.Equal(
            (3, 4, SettingSource.Tenant, null),
            (settings.MaxSeatsPerOrder, settings.HighestMaxSeatsPerOrder, settings.MaxSeatsPerOrderOrigin.SetIn,
                settings.MaxSeatsPerOrderOrigin.LockedBy));
    }

    [Fact]
    public async Task A_setting_the_platform_locked_is_read_only_for_a_tenant()
    {
        using var platform = PlatformAdmin();
        using var acme = TenantAdmin();
        await ChangePlatformAsync(platform, new() { MaxSeatsPerOrder = 5, IsLocked = true });

        using var refused = await PutAsync(acme, 3);

        await refused.AssertProblemAsync(HttpStatusCode.Conflict, "settings.locked");
        var settings = await SettingsAsync(acme);
        Assert.Equal(
            (5, new SettingOrigin { SetIn = SettingSource.Platform, LockedBy = SettingSource.Platform }),
            (settings.MaxSeatsPerOrder, settings.MaxSeatsPerOrderOrigin));
    }

    [Fact]
    public async Task The_platform_reads_its_own_default_limit_and_lock()
    {
        using var platform = PlatformAdmin();

        var before = await PlatformSettingsAsync(platform);
        await ChangePlatformAsync(
            platform,
            new() { MaxSeatsPerOrder = 5, HighestMaxSeatsPerOrder = 6, IsLocked = true });

        Assert.Equal(
            new()
            {
                MaxSeatsPerOrder = SeatingConstants.MaxSeatsPerOrder,
                MaxSeatsPerOrderOrigin = new() { SetIn = SettingSource.App, LockedBy = null },
                HighestMaxSeatsPerOrder = null,
                IsLocked = false,
            },
            before);
        Assert.Equal(
            new()
            {
                MaxSeatsPerOrder = 5,
                MaxSeatsPerOrderOrigin = new() { SetIn = SettingSource.Platform, LockedBy = null },
                HighestMaxSeatsPerOrder = 6,
                IsLocked = true,
            },
            await PlatformSettingsAsync(platform));
    }

    [Theory]
    [InlineData("Nearest", 6)]
    [InlineData("Reset", 2)]
    public async Task A_lower_limit_of_the_platform_corrects_the_tenants_above_it(string correction, int corrected)
    {
        using var platform = PlatformAdmin();
        using var acme = TenantAdmin();
        await ChangeAsync(acme, 9);
        var request = new ChangePlatformOrderSettingsRequest { MaxSeatsPerOrder = 2, HighestMaxSeatsPerOrder = 6 };

        using var count = await CountAsync(platform, "maxSeatsPerOrder=2&highestMaxSeatsPerOrder=6");
        using var undecided = await platform.PutAsJsonAsync(
            PlatformRoute,
            request,
            TestContext.Current.CancellationToken);
        using var decided = await platform.PutAsJsonAsync(
            PlatformRoute,
            new { request.MaxSeatsPerOrder, request.HighestMaxSeatsPerOrder, Correction = correction },
            TestContext.Current.CancellationToken);
        await api.Jobs.AdvanceAsync(
            TimeSpan.FromMinutes(5),
            api.Time.Advance,
            TestContext.Current.CancellationToken);

        Assert.Equal(1, (await count.ReadAsync<TenantsToCorrectResponse>()).Tenants);
        await undecided.AssertProblemAsync(HttpStatusCode.Conflict, "settings.correction-required");
        await decided.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Equal(corrected, await MaximumAsync(acme));
    }

    [Theory]
    [InlineData("maxSeatsPerOrder=5&")]
    [InlineData("")]
    public async Task The_count_takes_the_planned_default_instead_of_the_stored_one_above_the_new_limit(string planned)
    {
        using var platform = PlatformAdmin();
        using var acme = TenantAdmin();
        await ChangePlatformAsync(platform, new() { MaxSeatsPerOrder = 8 });
        await ChangeAsync(acme, 9);

        using var count = await CountAsync(platform, $"{planned}highestMaxSeatsPerOrder=6");

        Assert.Equal(1, (await count.ReadAsync<TenantsToCorrectResponse>()).Tenants);
    }

    [Fact]
    public async Task The_count_refuses_a_planned_default_above_the_new_limit_on_its_field()
    {
        using var platform = PlatformAdmin();

        using var refused = await CountAsync(platform, "maxSeatsPerOrder=8&highestMaxSeatsPerOrder=6");

        await refused.AssertValidationProblemAsync("maxSeatsPerOrder");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task A_value_out_of_range_is_refused_on_its_field(int maximum)
    {
        using var admin = TenantAdmin();

        using var response = await PutAsync(admin, maximum);

        await response.AssertStatusAsync(HttpStatusCode.BadRequest);
        Assert.Equal(SeatingConstants.MaxSeatsPerOrder, await MaximumAsync(admin));
    }

    [Fact]
    public async Task A_tenant_admin_cannot_change_the_platform_and_a_customer_changes_nothing()
    {
        using var admin = TenantAdmin();
        using var customer = api.Customer();
        var request = new ChangeOrderSettingsRequest { MaxSeatsPerOrder = 2 };

        using var platform = await admin.PutAsJsonAsync(PlatformRoute, request, TestContext.Current.CancellationToken);
        using var tenant = await customer.PutAsJsonAsync(Route, request, TestContext.Current.CancellationToken);

        await platform.AssertStatusAsync(HttpStatusCode.Forbidden);
        await tenant.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private HttpClient TenantAdmin(string tenant = ReservationsApi.Acme) =>
        api.Client(tenant, $"admin@{tenant}", ReservationsPermissions.SettingsManageTenant);

    private HttpClient PlatformAdmin() =>
        api.Client(ReservationsApi.Acme, "platform-admin", ReservationsPermissions.SettingsManagePlatform);

    private static async Task ChangeAsync(HttpClient client, int? maximum)
    {
        using var response = await PutAsync(client, maximum);
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, int? maximum) =>
        client.PutAsJsonAsync(
            Route,
            new ChangeOrderSettingsRequest { MaxSeatsPerOrder = maximum },
            TestContext.Current.CancellationToken);

    private static async Task ChangePlatformAsync(HttpClient client, ChangePlatformOrderSettingsRequest request)
    {
        using var response = await client.PutAsJsonAsync(
            PlatformRoute,
            request,
            TestContext.Current.CancellationToken);
        await response.AssertStatusAsync(HttpStatusCode.NoContent);
    }

    private static Task<HttpResponseMessage> CountAsync(HttpClient client, string query) =>
        client.GetAsync(
            new Uri($"{PlatformRoute}/tenants-to-correct?{query}", UriKind.Relative),
            TestContext.Current.CancellationToken);

    private static async Task<int> MaximumAsync(HttpClient client) => (await SettingsAsync(client)).MaxSeatsPerOrder;

    private static async Task<PlatformOrderSettingsResponse> PlatformSettingsAsync(HttpClient client)
    {
        using var response = await client.GetAsync(
            new Uri(PlatformRoute, UriKind.Relative),
            TestContext.Current.CancellationToken);
        return await response.ReadAsync<PlatformOrderSettingsResponse>();
    }

    private static async Task<OrderSettingsResponse> SettingsAsync(HttpClient client)
    {
        using var response = await client.GetAsync(
            new Uri(Route, UriKind.Relative),
            TestContext.Current.CancellationToken);
        return await response.ReadAsync<OrderSettingsResponse>();
    }
}
