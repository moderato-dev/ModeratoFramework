using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.MultiTenancy;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.EntityFrameworkCore.Combined.Tests.Fixtures;

/// <summary>A tenant-owned row the consuming module writes in the tenant restored from the message.</summary>
public sealed class InvoiceRow
{
    public long Id { get; set; }

    public string Customer { get; set; } = string.Empty;
}

/// <summary>The consuming module's DbContext: tenant isolation and its own inbox.</summary>
public sealed class InvoicingDbContext(
    DbContextOptions<InvoicingDbContext> options,
    ITenantContext tenantContext
) : DbContext(options),
    ITenantIsolatedDbContext
{
    public const string Schema = "invoicing";

    public DbSet<InvoiceRow> Invoices => Set<InvoiceRow>();

    public TenantIsolation TenantIsolation { get; } = new(tenantContext);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyModeratoOutbox();
        modelBuilder.Entity<InvoiceRow>(invoice =>
        {
            invoice.ToTable("Invoices");
            invoice.Property(i => i.Customer).HasMaxLength(100);
            invoice.IsTenantOwned();
        });
    }
}

/// <summary>Invoices placed orders: its handler's save commits the invoice and the inbox row.</summary>
public sealed class CreateInvoice(
    InvoicingDbContext db
) : IIntegrationEventHandler<OrderPlacedIntegrationEvent>
{
    public async Task<MessageOutcome> HandleAsync(
        OrderPlacedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        db.Invoices.Add(new InvoiceRow { Customer = integrationEvent.Customer });
        await db.SaveChangesAsync(cancellationToken);
        return MessageOutcome.Handled;
    }
}

/// <summary>What a subscriber of the orders module's audit records received, and in which tenant scope.</summary>
public sealed class AuditProbe
{
    private readonly ConcurrentQueue<(AuditRecordedIntegrationEvent Record, string? ScopeTenant)> _received = new();

    public IReadOnlyList<(AuditRecordedIntegrationEvent Record, string? ScopeTenant)> Received => [.. _received];

    public void Add(AuditRecordedIntegrationEvent record, string? scopeTenant) =>
        _received.Enqueue((record, scopeTenant));
}

/// <summary>Stands in for the central audit module.</summary>
public sealed class ProbeAuditRecord(
    AuditProbe probe,
    ITenantContext tenantContext
) : IIntegrationEventHandler<AuditRecordedIntegrationEvent>
{
    public Task<MessageOutcome> HandleAsync(
        AuditRecordedIntegrationEvent integrationEvent,
        MessageContext context,
        CancellationToken cancellationToken)
    {
        probe.Add(integrationEvent, tenantContext.TenantId?.Value);
        return Task.FromResult(MessageOutcome.Handled);
    }
}

/// <summary>The consuming modules' <c>Install</c>.</summary>
public static class InvoicingModule
{
    public static IServiceCollection AddInvoicingModule(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<InvoicingDbContext>(
            options => options.UseSqlServer(connectionString).UseTenantIsolation());
        services.AddMessaging("invoicing", m => m
            .On<OrderPlacedIntegrationEvent>().HandleWith<CreateInvoice>()
            .UseEntityFrameworkOutbox<InvoicingDbContext>());
        services.AddSingleton(new AuditProbe());
        services.AddMessaging("auditProbe", m => m
            .SubscribesAs<AuditRecordedIntegrationEvent, ProbeAuditRecord>(
                AuditRecordedIntegrationEvent.MessageTypeOf(OrdersModule.Name))
            .UseInMemoryStores());
        return services;
    }
}
