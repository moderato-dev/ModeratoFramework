using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Queries;

/// <summary>The body of <c>QUERY /users</c>: the users of the caller's tenant (without a tenant: of the platform or the
/// app), by name. A caller with the permission on units only gets the users with a role there.</summary>
public sealed record UsersQuery : PageRequest
{
    /// <summary>Part of the display name.</summary>
    /// <example>ada</example>
    [MaxLength(StringLengths.Default)]
    public string? Search { get; init; }

    /// <summary>Only users who can sign in, or only disabled ones; empty: both.</summary>
    /// <example>true</example>
    public bool? IsEnabled { get; init; }

    /// <summary>Only users with this role (its key), on any level the caller sees.</summary>
    /// <example>teller</example>
    [MaxLength(StringLengths.Default)]
    public string? Role { get; init; }

    /// <summary>Only users who last signed in then; empty: all.</summary>
    /// <example>NotIn90Days</example>
    public LastSignIn? LastSignIn { get; init; }

    /// <summary>The column to sort on.</summary>
    /// <example>LastSignIn</example>
    public UserSort Sort { get; init; }

    /// <summary>The order of that column.</summary>
    /// <example>Descending</example>
    public SortDirection Direction { get; init; }
}

/// <summary>When a user last signed in.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<LastSignIn>))]
public enum LastSignIn
{
    /// <summary>In the last 7 days.</summary>
    In7Days,

    /// <summary>In the last 30 days.</summary>
    In30Days,

    /// <summary>Not in the last 90 days, or never.</summary>
    NotIn90Days,

    /// <summary>Never.</summary>
    Never,
}

/// <summary>The columns the users can be sorted on; the first is the default.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UserSort>))]
public enum UserSort
{
    /// <summary>The display name.</summary>
    Name,

    /// <summary>The last sign-in; never is lowest.</summary>
    LastSignIn,
}
