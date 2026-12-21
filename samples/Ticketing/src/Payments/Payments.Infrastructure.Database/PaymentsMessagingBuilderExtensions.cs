using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Payments.Domain.Payments;

namespace Payments.Infrastructure.Database;

/// <summary>The database side of the module's messaging.</summary>
public static class PaymentsMessagingBuilderExtensions
{
    /// <summary>
    /// Outbox and inbox in <see cref="PaymentsDbContext"/> (committed with the use case), and auditing of the payments.
    /// </summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UsePaymentsDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<PaymentsDbContext>()
        .UseEntityFrameworkAuditing<PaymentsDbContext>(
            audit => audit.Entity<Payment>("payment", aggregate => aggregate.Id));
}
