using Reservations.Infrastructure.Database.DiscountCodes;
using Reservations.Infrastructure.Database.Orders;
using Reservations.Infrastructure.Database.Seatings;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Reservations.Infrastructure.Database;

/// <summary>The database side of the module's messaging: the rows stay internal to this project.</summary>
public static class ReservationsMessagingBuilderExtensions
{
    /// <summary>Outbox and inbox in <see cref="ReservationsDbContext"/> (committed with the use case), and auditing of the seating, order and discount code rows.</summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UseReservationsDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<ReservationsDbContext>()
        .UseEntityFrameworkAuditing<ReservationsDbContext>(audit => audit
            .Entity<SeatingRow>("seating", row => row.Id)
            .Entity<OrderRow>("order", row => row.Id)
            .Entity<DiscountCodeRow>("discount-code", row => row.Id));
}
