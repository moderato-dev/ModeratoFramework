using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Customers.Requests;

/// <summary>The bank's own key for the sanctions screening. No response ever returns it.</summary>
public sealed record SetSanctionsApiKeyRequest
{
    /// <summary>The new key.</summary>
    /// <example>the key from the screening provider</example>
    [Required, MaxLength(StringLengths.Default)]
    public required string ApiKey { get; init; }
}
