using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Orders.Responses;

/// <summary>The discount of an order: the best single one.</summary>
public sealed record OrderDiscountResponse
{
    /// <summary>Group or code.</summary>
    /// <example>Code</example>
    public required DiscountKind Kind { get; init; }

    /// <summary>The code, for a code discount.</summary>
    /// <example>SPRING20</example>
    public string? Code { get; init; }

    /// <summary>The percentage.</summary>
    /// <example>20</example>
    public required int Percentage { get; init; }

    /// <summary>The amount taken off, in euro cents.</summary>
    /// <example>2000</example>
    public required int AmountInCents { get; init; }
}
