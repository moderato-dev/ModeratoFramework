using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Payments.Domain.Payments;

namespace Payments.Infrastructure.Database;

public static class PaymentsMessagingBuilderExtensions
{
    public static ModuleMessagingBuilder UsePaymentsDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<PaymentsDbContext>()
        .UseEntityFrameworkAuditing<PaymentsDbContext>(
            audit => audit.Entity<Payment>("payment", aggregate => aggregate.Id));
}
