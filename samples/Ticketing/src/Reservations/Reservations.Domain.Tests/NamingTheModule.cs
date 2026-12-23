using Reservations.Domain.Shared;

namespace Reservations.Domain.Tests;

public sealed class NamingTheModule
{
    [Fact]
    public void The_module_name_is_camelCase()
    {
        Assert.Matches("^[a-z][a-zA-Z0-9]*$", ReservationsNames.Module);
    }

    [Fact]
    public void The_schema_is_the_module_name()
    {
        Assert.Equal(ReservationsNames.Module, ReservationsNames.Schema);
    }
}
