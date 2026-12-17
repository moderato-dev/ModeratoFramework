using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Payments.Infrastructure.Database.Payments;

namespace Payments.Infrastructure.Database;

/// <summary>The database side of the module's messaging: the rows stay internal to this project.</summary>
public static class PaymentsMessagingBuilderExtensions
{
    /// <summary>Outbox and inbox in <see cref="PaymentsDbContext"/> (committed with the use case), and auditing of the payment rows.</summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UsePaymentsDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<PaymentsDbContext>()
        .UseEntityFrameworkAuditing<PaymentsDbContext>(audit => audit.Entity<PaymentRow>("payment", row => row.Id));
}
