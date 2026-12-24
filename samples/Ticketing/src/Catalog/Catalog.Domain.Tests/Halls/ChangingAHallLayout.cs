using Catalog.Domain.Halls;
using Catalog.Domain.Shared.Halls.Errors;
using Moderato.Testing;

namespace Catalog.Domain.Tests.Halls;

public sealed class ChangingAHallLayout
{
    private static readonly HallLayout Bigger = HallLayout.Create(StoredHalls.ZonesWithSeats(120)).AssertSuccess();

    [Fact]
    public void A_hall_without_future_performances_gets_the_new_layout()
    {
        var hall = StoredHalls.Small();

        hall.ChangeLayout(Bigger, futurePerformances: 0).AssertSuccess();

        Assert.Equal(120, hall.Layout.Capacity);
    }

    [Fact]
    public void A_hall_with_future_performances_cannot_change_its_layout()
    {
        var hall = StoredHalls.Small();

        var error = hall.ChangeLayout(
            Bigger,
            futurePerformances: 2).AssertFailure().Is<HallErrors.HasFuturePerformances>();

        Assert.Equal(2, error.Count);
        Assert.Equal(8, hall.Layout.Capacity);
    }
}
