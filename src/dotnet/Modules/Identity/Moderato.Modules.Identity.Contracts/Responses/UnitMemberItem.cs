namespace Moderato.Modules.Identity.Contracts.Responses;

/// <summary>A user with a role on a unit, or on a unit above it that also counts here. Users with a role for the whole
/// tenant only are not listed.</summary>
public sealed record UnitMemberItem
{
    /// <summary>The user.</summary>
    /// <example>0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48</example>
    public required Guid UserId { get; init; }

    /// <summary>The name shown in the app.</summary>
    /// <example>Jane Doe</example>
    public required string DisplayName { get; init; }

    /// <summary>The e-mail address, when the app knows it.</summary>
    /// <example>jane@contoso.test</example>
    public string? Email { get; init; }

    /// <summary>The roles that count here; <c>unitId</c> says on which unit each one is given.</summary>
    public required IReadOnlyList<UserRoleItem> Roles { get; init; }
}
