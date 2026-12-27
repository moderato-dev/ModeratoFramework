using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Reservations.Application.Contracts.Orders.Requests;

/// <summary>Who pays: fixes the amount and asks Payments to start a payment.</summary>
public sealed record RequestCheckoutRequest
{
    /// <summary>The buyer's email address.</summary>
    /// <example>ada@example.com</example>
    [Required, MaxLength(StringLengths.Email)]
    public required string BuyerEmail { get; init; }

    /// <summary>The buyer's name.</summary>
    /// <example>Ada Lovelace</example>
    [Required, MaxLength(StringLengths.Name)]
    public required string BuyerName { get; init; }
}
