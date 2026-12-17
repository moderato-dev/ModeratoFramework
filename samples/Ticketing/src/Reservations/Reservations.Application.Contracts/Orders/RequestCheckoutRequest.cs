using System.ComponentModel.DataAnnotations;
using Reservations.Domain.Shared.Orders;

namespace Reservations.Application.Contracts.Orders;

/// <summary>Who pays: fixes the amount and asks Payments to start a payment.</summary>
public sealed record RequestCheckoutRequest
{
    /// <summary>The buyer's email address.</summary>
    /// <example>ada@example.com</example>
    [Required, MaxLength(OrderConstants.BuyerEmailMaxLength)]
    public required string BuyerEmail { get; init; }

    /// <summary>The buyer's name.</summary>
    /// <example>Ada Lovelace</example>
    [Required, MaxLength(OrderConstants.BuyerNameMaxLength)]
    public required string BuyerName { get; init; }
}
