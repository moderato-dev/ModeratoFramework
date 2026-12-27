using Catalog.Application.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.AspNetCore.Identity;
using Moderato.Http;
using Moderato.Jobs.InMemory;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;
using Moderato.Migrations;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Payments.Application.Contracts;
using Payments.Domain.Shared;
using Payments.Infrastructure.FakePsp;
using Payments.IntegrationTests.Fixtures;
using Reservations.Application.Contracts;
using Ticketing.Host;
using Ticketing.Host.Roles;
using Ticketing.Host.Seeding;
using Ticketing.Migrator;

namespace Ticketing.FlowTests.Fixtures;

public class TicketingApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";

    public const string Globex = "0193f000-0000-7000-8000-000000000002";

    public const string WebhookSecret = "flow-tests-webhook-secret";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    protected override string ConnectionStringName => PaymentsNames.ConnectionStringName;
    public CaughtMail Mail { get; } = new();

    public FakePspServer Psp { get; } = new();

    public virtual async Task SettleAsync(Func<Task<bool>> isDone, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isDone);
        for (var round = 0; round < 30; round++)
        {
            var relayed = await RelayAsync(cancellationToken);
            await Factory.Services.GetRequiredService<InMemoryJobs>().RunDueAsync(cancellationToken);
            if (await isDone())
                return;

            if (relayed == 0 && round > 0)
                break;
        }

        Assert.Fail("The flow settled without reaching the expected state.");
    }

    public virtual Task PassAsync(TimeSpan duration, CancellationToken cancellationToken) =>
        Factory.Services.GetRequiredService<InMemoryJobs>().AdvanceAsync(duration, Time.Advance, cancellationToken);

    protected static TimeSpan SettleTimeout => Patience;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await DemoData.CreateTenantsAsync(Services, CancellationToken.None);
    }

    protected override IReadOnlyCollection<string> OtherConnectionStringNames =>
        [HostSettings.DefaultConnectionStringName];

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        ModeratoMigrator.MigrateAsync(
            MigrationConfiguration(connectionString),
            DatabaseMigrations.Configure,
            cancellationToken);

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        factory
            .WithSetting("environment", "Testing")
            .WithSetting(
                ConfigurationPath.Combine(OutboxRelayOptions.SectionName, nameof(OutboxRelayOptions.IsEnabled)),
                "false")
            .WithSetting(
                ConfigurationPath.Combine(WebHostOptions.Section, nameof(WebHostOptions.IsJobsWorkerEnabled)),
                "false")
            .WithSetting(
                ConfigurationPath.Combine(FakePspOptions.Section, nameof(FakePspOptions.WebhookSecret)),
                WebhookSecret)
            .WithSetting(
                ConfigurationPath.Combine(
                    ModeratoHttpClientOptions.SectionName,
                    FakePspClient.ClientName,
                    nameof(ModeratoHttpClientOptions.AttemptTimeout)),
                "00:00:00.200")
            .ConfigureServices(services =>
            {
                services.Replace(ServiceDescriptor.Singleton<IMailTransport>(Mail));
                services.AddHttpClient(FakePspClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => Psp);
            });
        ConfigureTransport(factory);
    }

    protected virtual void ConfigureTransport(ModeratoWebApplicationFactory<Program> factory)
    {
    }

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Customer(string userId, string tenant = Acme) =>
        Client(tenant, userId, ReservationsPermissions.OrdersPlace);

    public HttpClient Programmer(string tenant = Acme) =>
        Client(tenant, $"programmer@{tenant}", [.. CatalogPermissions.All]);

    // In an app with units the audit log asks the roles in the database, not the claims: the admin is a stored user.
    public async Task<HttpClient> AdminAsync(string tenant, CancellationToken cancellationToken)
    {
        var id = AppUserId.New(Time);
        await using var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        var users = scope.ServiceProvider.GetRequiredService<IAppUserStore>();
        await users.CreateAsync(
            new AppUser(id, "Admin"),
            new UserLoginInfo("test", id.ToString(), "Test"),
            cancellationToken);
        await users.SetRolesAsync(id, [AdminRole.Name], cancellationToken);
        var permissions = await scope.ServiceProvider.GetRequiredService<IRolePermissions>().GetAsync(
            [AdminRole.Name],
            cancellationToken);
        return Client(tenant, id.ToString(), [.. permissions]);
    }

    public HttpClient BackOffice(string tenant = Acme) =>
        Client(
            tenant,
            $"office@{tenant}",
            [
                ReservationsPermissions.OrdersManage,
                ReservationsPermissions.DiscountsManage,
                ReservationsPermissions.Read,
                .. PaymentsPermissions.All
            ]);
}
