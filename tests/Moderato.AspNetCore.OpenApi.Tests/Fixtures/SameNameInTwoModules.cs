namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures.Catalog
{
    /// <summary>A seat of a hall.</summary>
    /// <param name="Number">The seat number.</param>
    public sealed record Seat(int Number);
}

namespace Moderato.AspNetCore.OpenApi.Tests.Fixtures.Reservations
{
    /// <summary>A seat of a performance.</summary>
    /// <param name="Number">The seat number.</param>
    /// <param name="IsHeld">Whether a buyer holds it.</param>
    public sealed record Seat(int Number, bool IsHeld);
}
