using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Outbox.Tests;

public sealed class RegisteringTheEntityFrameworkOutbox
{
    [Fact]
    public void Registers_the_modules_outbox_and_inbox_stores_keyed_and_scoped()
    {
        var services = new ServiceCollection().AddEntityFrameworkOutbox<OrdersDbContext>("orders");

        Assert.Equal(
            ServiceLifetime.Scoped,
            Assert.Single(
                services,
                d => d.ServiceType == typeof(IOutboxStore) && Equals(d.ServiceKey, "orders")).Lifetime);
        Assert.Equal(
            ServiceLifetime.Scoped,
            Assert.Single(
                services,
                d => d.ServiceType == typeof(IInboxStore) && Equals(d.ServiceKey, "orders")).Lifetime);
    }

    [Fact]
    public void Registers_from_the_modules_messaging_builder_under_its_name()
    {
        var services = new ServiceCollection();

        services.AddMessaging(
            "orders",
            m => m.Publishes<OrderPlacedIntegrationEvent>().UseEntityFrameworkOutbox<OrdersDbContext>());

        Assert.Single(services, d => d.ServiceType == typeof(IOutboxStore) && Equals(d.ServiceKey, "orders"));
        Assert.Single(services, d => d.ServiceType == typeof(IInboxStore) && Equals(d.ServiceKey, "orders"));
    }

    [Theory]
    [InlineData("Orders")]
    [InlineData("order-service")]
    [InlineData("")]
    public void Rejects_a_module_name_that_is_not_camelCase(string module) =>
        Assert.Throws<ArgumentException>(
            () => new ServiceCollection().AddEntityFrameworkOutbox<OrdersDbContext>(module));

    [Fact]
    public void Rejects_a_second_registration_for_the_same_module()
    {
        var services = new ServiceCollection().AddEntityFrameworkOutbox<OrdersDbContext>("orders");

        Assert.Throws<InvalidOperationException>(() => services.AddEntityFrameworkOutbox<ShippingDbContext>("orders"));
    }

    [Fact]
    public void Resolves_the_stores_over_the_scopes_DbContext()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IOutboxSignal>(new CountingOutboxSignal());
        services.AddDbContext<OrdersDbContext>(
            options => options.UseSqlServer("Server=unused;Database=unused;TrustServerCertificate=True"));
        services.AddEntityFrameworkOutbox<OrdersDbContext>("orders");
        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredKeyedService<IOutboxStore>("orders"));
        Assert.NotNull(scope.ServiceProvider.GetRequiredKeyedService<IInboxStore>("orders"));
        Assert.NotNull(scope.ServiceProvider.GetRequiredKeyedService<IOutboxUnitOfWork>("orders"));
    }
}
