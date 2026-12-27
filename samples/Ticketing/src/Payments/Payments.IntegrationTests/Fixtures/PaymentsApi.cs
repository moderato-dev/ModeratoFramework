using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Http;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Testing.Integration;
using Payments.Application.Contracts;
using Payments.Database.Migrations;
using Payments.Domain.Shared;
using Payments.Infrastructure.FakePsp;
using Payments.Module;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Domain.Shared.Orders.Errors;

namespace Payments.IntegrationTests.Fixtures;

public sealed class PaymentsApi(
    TestSqlServer sqlServer
) : ModuleFixture<PaymentsModule>(sqlServer)
{
    public const string Acme = "0193f000-0000-7000-8000-000000000001";
    public const string Globex = "0193f000-0000-7000-8000-000000000002";
    public const string WebhookSecret = "payments-tests-webhook-secret";

    protected override string ConnectionStringName => PaymentsNames.Module;
    public FakePspServer Psp { get; } = new();
    public ScriptedPayableOrders Orders { get; } = new();

    public AsyncServiceScope TenantScope(string tenant = Acme)
    {
        var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenant, null));
        return scope;
    }

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        PaymentsMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    protected override void ConfigureHost(ModuleHostBuilder builder) => builder
        .WithTenants(Acme, Globex)
        .WithCultures("en", "nl")
        .WithSetting(PspSetting(nameof(FakePspOptions.WebhookSecret)), WebhookSecret)
        .WithSetting(
            PspSetting(nameof(FakePspOptions.ReturnUrl)),
            "https://ticketing.test/booking/orders/{orderId}")
        .WithSetting(PspClientSetting(nameof(ModeratoHttpClientOptions.BaseAddress)), "https://psp.example.com/")
        .WithSetting(PspClientSetting(nameof(ModeratoHttpClientOptions.AttemptTimeout)), "00:00:00.200")
        .ReplaceService<IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>>>(Orders)
        .ConfigureServices(services =>
            services.AddHttpClient(FakePspClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => Psp));

    private static string PspSetting(string name) => ConfigurationPath.Combine(FakePspOptions.Section, name);

    private static string PspClientSetting(string name) =>
        ConfigurationPath.Combine(ModeratoHttpClientOptions.SectionName, FakePspClient.ClientName, name);

    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));

    public HttpClient Customer(string userId = "customer-1", string tenant = Acme) => Client(tenant, userId);

    public HttpClient BackOffice(string tenant = Acme) =>
        Client(tenant, $"office@{tenant}", [.. PaymentsPermissions.All]);
}
