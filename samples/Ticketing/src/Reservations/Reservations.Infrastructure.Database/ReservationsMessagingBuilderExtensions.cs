using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;

namespace Reservations.Infrastructure.Database;

/// <summary>The database side of the module's messaging.</summary>
public static class ReservationsMessagingBuilderExtensions
{
    /// <summary>
    /// Outbox and inbox in <see cref="ReservationsDbContext"/> (committed with the use case), and auditing of the
    /// seatings, orders and discount codes.
    /// </summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UseReservationsDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<ReservationsDbContext>()
        .UseEntityFrameworkAuditing<ReservationsDbContext>(audit => audit
            .Entity<Seating>("seating", aggregate => aggregate.Id)
            .Entity<Order>("order", aggregate => aggregate.Id)
            .Entity<DiscountCode>("discount-code", aggregate => aggregate.Id));
}
