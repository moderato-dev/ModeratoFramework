using System.ComponentModel.DataAnnotations;
using Banking.Domain.Shared.Accounts;
using Moderato.Contracts;

namespace Banking.Application.Contracts.Accounts.Requests;

/// <summary>Renames an account (<c>PUT</c> with <c>If-Match</c>).</summary>
public sealed record RenameAccountRequest
{
    /// <summary>The new name.</summary>
    /// <example>Rainy day</example>
    [Required, MaxLength(StringLengths.Name), RegularExpression(AccountConstants.NamePattern)]
    public required string Name { get; init; }
}
