using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.EntityFrameworkCore.Concurrency;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.EntityFrameworkCore;
using Moderato.StronglyTypedValues;
using Moderato.StronglyTypedValues.EntityFrameworkCore;

namespace Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;

/// <summary>The order aggregate's ID: <c>long</c> identity, known after the insert.</summary>
[StronglyTypedId]
public readonly partial record struct OrderId(long Value);

/// <summary>An order line's ID: <c>long</c> identity.</summary>
[StronglyTypedId]
public readonly partial record struct OrderLineId(long Value);

/// <summary>The basket aggregate's ID: <c>long</c> identity, known after the insert.</summary>
[StronglyTypedId]
public readonly partial record struct BasketId(long Value);

public sealed record BasketOrdered(string Customer) : IDomainEvent;

/// <summary>An aggregate EF Core maps directly (ADR-0050): no row class; its lines are an owned child table.</summary>
public sealed class Basket : AggregateRoot
{
    private readonly List<BasketLine> _lines = [];

    private Basket()
    {
    }

    public BasketId Id { get; private set; }

    public string Customer { get; private set; } = string.Empty;

    public IReadOnlyList<BasketLine> Lines => _lines;

    public static Basket Open(string customer) => new() { Customer = customer };

    public void GuardAnother() => MarkChanged();

    public void Order() => Raise(new BasketOrdered(Customer));

    public void Rename(string customer) => Customer = customer;

    public void Add(string product, int quantity) => _lines.Add(new BasketLine(product, quantity));

    public void ChangeQuantity(string product, int quantity) =>
        _lines.Single(l => l.Product == product).ChangeQuantity(quantity);

    public void Remove(string product) => _lines.RemoveAll(l => l.Product == product);
}

/// <summary>A line of a basket: an owned entity in its own table, loaded and saved with the basket.</summary>
public sealed class BasketLine
{
    public BasketLine(string product, int quantity)
    {
        Product = product;
        Quantity = quantity;
    }

    public string Product { get; private set; }

    public int Quantity { get; private set; }

    internal void ChangeQuantity(int quantity) => Quantity = quantity;
}

/// <summary>The order aggregate, as far as saving needs it: its loaded version.</summary>
public sealed class Order(
    long version = 0
) : AggregateRoot(version);

/// <summary>Published when an order is placed.</summary>
public sealed record OrderPlacedIntegrationEvent(string Customer) : IIntegrationEvent<OrderPlacedIntegrationEvent>
{
    public static string MessageType => OrdersModule.OrderPlaced;
}

/// <summary>Root row: typed identity key, version, tenant-owned, audit columns.</summary>
public sealed class OrderRow
{
    public OrderId Id { get; set; }

    public string Customer { get; set; } = string.Empty;

    public long Version { get; set; }

    public ICollection<OrderLineRow> Lines { get; } = [];
}

/// <summary>Child row: guarded by the root's version, its own identity key, tenant-owned.</summary>
public sealed class OrderLineRow
{
    public OrderLineId Id { get; set; }

    public OrderId OrderId { get; set; }

    public string Product { get; set; } = string.Empty;

    public int Quantity { get; set; }
}

/// <summary>
/// The orders module's DbContext with every EF Core package of the framework, as an application writes it.
/// </summary>
public sealed class OrdersDbContext(
    DbContextOptions<OrdersDbContext> options,
    ITenantContext tenantContext,
    IEnumerable<IStronglyTypedValueCatalog> idCatalogs
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public const string Schema = "orders";

    public DbSet<OrderRow> Orders => Set<OrderRow>();

    public DbSet<OrderLineRow> Lines => Set<OrderLineRow>();

    public DbSet<Basket> Baskets => Set<Basket>();

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.UseStronglyTypedValues(idCatalogs);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("Orders");
            order.Property(o => o.Customer).HasMaxLength(100);
            order.HasVersion(o => o.Version);
            order.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId);
            order.IsTenantOwned();
            order.HasAuditColumns();
        });
        modelBuilder.Entity<OrderLineRow>(line =>
        {
            line.ToTable("OrderLines");
            line.Property(l => l.Product).HasMaxLength(100);
            line.IsTenantOwned();
            line.HasAuditColumns();
        });
        modelBuilder.Entity<Basket>(basket =>
        {
            basket.ToTable("Baskets");
            basket.Property(b => b.Customer).HasMaxLength(100);
            basket.HasVersion();
            basket.IsTenantOwned();
            basket.HasAuditColumns();
            basket.OwnsMany(b => b.Lines, line =>
            {
                line.ToTable("BasketLines");
                line.WithOwner().HasForeignKey("BasketId");
                line.Property(l => l.Product).HasMaxLength(100);
                line.IsTenantOwned();
                line.HasAuditColumns();
            });
        });
    }
}

/// <summary>
/// Where the module's registrations go relative to each other: the pitfalls an application can run into.
/// </summary>
public enum Registration
{
    /// <summary>
    /// As documented: <c>AddDbContext(...UseTenantIsolation())</c>, then <c>AddMessaging(m =>
    /// m.UseEntityFrameworkOutbox().UseEntityFrameworkAuditing())</c>.
    /// </summary>
    DbContextFirst,

    /// <summary>
    /// <c>AddMessaging(...)</c> before <c>AddDbContext(...)</c>: the audit interceptor is added before the tenant
    /// guard.
    /// </summary>
    MessagingFirst,

    /// <summary>
    /// <c>AddEntityFrameworkOutbox</c> on its own (not through the messaging builder), after <c>AddMessaging</c>.
    /// </summary>
    OutboxOutsideMessaging,
}

/// <summary>The orders module's <c>Install</c>: explicit registrations, no scanning.</summary>
public static class OrdersModule
{
    public const string Name = "orders";

    public const string OrderPlaced = "orders.order-placed.v1";

    public static IServiceCollection AddOrdersModule(
        this IServiceCollection services,
        string connectionString,
        Registration registration = Registration.DbContextFirst)
    {
        services.AddStronglyTypedValues(TestsStronglyTypedValues.Catalog);
        services.AddAuditPolicy(Name, AuditLevel.Full);
        switch (registration)
        {
            case Registration.DbContextFirst:
                AddDatabase(services, connectionString);
                services.AddMessaging(Name, m => Messaging(m).UseEntityFrameworkOutbox<OrdersDbContext>());
                break;
            case Registration.MessagingFirst:
                services.AddMessaging(Name, m => Messaging(m).UseEntityFrameworkOutbox<OrdersDbContext>());
                AddDatabase(services, connectionString);
                break;
            case Registration.OutboxOutsideMessaging:
                AddDatabase(services, connectionString);
                services.AddMessaging(Name, m => Messaging(m));
                services.AddEntityFrameworkOutbox<OrdersDbContext>(Name);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(registration), registration, null);
        }

        return services;
    }

    private static void AddDatabase(IServiceCollection services, string connectionString) =>
        services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(connectionString).UseTenantIsolation());

    private static ModuleMessagingBuilder Messaging(ModuleMessagingBuilder m) => m
        .Publishes<OrderPlacedIntegrationEvent>()
        .UseEntityFrameworkAuditing<OrdersDbContext>(audit => audit
            .Entity<OrderRow>("order", order => order.Id)
            .Entity<OrderLineRow>("orderLine", line => line.Id));
}
