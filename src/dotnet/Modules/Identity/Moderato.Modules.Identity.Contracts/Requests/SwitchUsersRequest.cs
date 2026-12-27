using System.ComponentModel.DataAnnotations;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Requests;

/// <summary>Disables or enables several users.</summary>
public sealed record SwitchUsersRequest
{
    /// <summary>The app user IDs; at most one full page of a list.</summary>
    /// <example>["0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"]</example>
    [Required, MinLength(1), MaxLength(PageRequest.MaxPageSize)]
    public required IReadOnlyList<Guid> AppUserIds { get; init; }
}
