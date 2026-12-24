using Reservations.Domain.Shared.Seatings;

namespace Reservations.Application.Orders;

public sealed class OrderSettings
{
    public const string Section = "Reservations:Orders";
    public const int HighestMaxSeatsPerOrder = 50;

    public int MaxSeatsPerOrder { get; set; } = SeatingConstants.MaxSeatsPerOrder;
}
