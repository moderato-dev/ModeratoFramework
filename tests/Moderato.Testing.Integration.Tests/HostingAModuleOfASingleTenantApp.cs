using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Testing.Integration.Tests.Fixtures;

namespace Moderato.Testing.Integration.Tests;

public sealed class HostingAModuleOfASingleTenantApp
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static ModuleHostBuilder SingleTenant() =>
        ModuleHostBuilder.For<SingleTenantModule>().WithoutMultiTenancy();

    [Fact]
    public async Task A_signed_in_user_needs_no_tenant_and_the_host_has_no_tenant_context()
    {
        await using var host = await SingleTenant().StartAsync(Cancellation);
        using var client = host.CreateClientAs(user => user.WithId("u1"));

        var who = await client.GetStringAsync(new Uri("/api/single-tenant/who", UriKind.Relative), Cancellation);

        Assert.Equal("u1", who);
        await using var scope = host.Services.CreateAsyncScope();
        Assert.Null(scope.ServiceProvider.GetService<ITenantContext>());
    }

    [Fact]
    public async Task An_event_is_delivered_without_a_tenant_and_handled_once()
    {
        await using var host = await SingleTenant().StartAsync(Cancellation);
        var messageId = Guid.CreateVersion7();

        var first = await host.DeliverAsync(new PartnerNotified("ref-1"), messageId, Cancellation);
        var second = await host.DeliverAsync(new PartnerNotified("ref-1"), messageId, Cancellation);
        var other = await host.DeliverAsync(new PartnerNotified("ref-2"), Cancellation);

        Assert.Equal(
            [DeliveryStatus.Handled, DeliveryStatus.Duplicate, DeliveryStatus.Handled],
            [Assert.Single(first).Status, Assert.Single(second).Status, Assert.Single(other).Status]);
        Assert.Equal(
            [("ref-1", null), ("ref-2", null)],
            host.Services.GetRequiredService<ReceivedNotifications>().All);
    }

    [Fact]
    public async Task Tenants_and_no_multi_tenancy_exclude_each_other() =>
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => SingleTenant().WithTenants(TestTenants.Acme).StartAsync(Cancellation));
}
