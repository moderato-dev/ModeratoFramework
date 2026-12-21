using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Reservations.Domain.DiscountCodes;
using Reservations.Domain.Orders;
using Reservations.Domain.Seatings;

namespace Reservations.Infrastructure.Database;

public static class ReservationsMessagingBuilderExtensions
{
    public static ModuleMessagingBuilder UseReservationsDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<ReservationsDbContext>()
        .UseEntityFrameworkAuditing<ReservationsDbContext>(audit => audit
            .Entity<Seating>("seating", aggregate => aggregate.Id)
            .Entity<Order>("order", aggregate => aggregate.Id)
            .Entity<DiscountCode>("discount-code", aggregate => aggregate.Id));
}
