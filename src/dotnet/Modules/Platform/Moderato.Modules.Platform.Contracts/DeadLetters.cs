using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Moderato.Contracts;

namespace Moderato.Modules.Platform.Contracts;

/// <summary>What a dead letter is.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<DeadLetterKind>))]
public enum DeadLetterKind
{
    /// <summary>An integration event that was not delivered.</summary>
    Message,

    /// <summary>A background job that will not run again.</summary>
    Job,
}

/// <summary>The body of <c>QUERY /api/moderato/platform/dead-letters</c>.</summary>
public sealed record DeadLettersQuery : PageRequest, IQuery<PagedResult<DeadLetterListItem>>
{
    /// <summary>Only messages or only jobs; empty: both.</summary>
    public DeadLetterKind? Kind { get; init; }

    /// <summary>Part of the type or the source.</summary>
    /// <example>payments</example>
    [MaxLength(StringLengths.Default)]
    public string? Search { get; init; }
}

/// <summary>A dead letter in the list: never its content.</summary>
public sealed record DeadLetterListItem
{
    /// <summary>Message or job.</summary>
    public required DeadLetterKind Kind { get; init; }

    /// <summary>The ID; opaque.</summary>
    public required string Id { get; init; }

    /// <summary>The message type or the job name.</summary>
    /// <example>payments.payment-succeeded.v1</example>
    public required string Type { get; init; }

    /// <summary>When it died.</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Why it died, cut before any quoted or detailed part: an error text can repeat field values.</summary>
    /// <example>Rejected</example>
    public required string Error { get; init; }

    /// <summary>The attempts made.</summary>
    public required int Attempts { get; init; }

    /// <summary>The module or service the message or job belongs to.</summary>
    /// <example>payments</example>
    public required string Source { get; init; }

    /// <summary>The tenant of the message; empty for host scope.</summary>
    public string? TenantId { get; init; }
}

/// <summary>Points at one dead letter.</summary>
public sealed record DeadLetterRef
{
    /// <summary>Message or job.</summary>
    public required DeadLetterKind Kind { get; init; }

    /// <summary>The ID from the list.</summary>
    [Required]
    [MaxLength(StringLengths.Default)]
    public required string Id { get; init; }
}

/// <summary>The content of a dead letter; needs its own permission, and the view is audited.</summary>
public sealed record DeadLetterContentResponse
{
    /// <summary>Message or job.</summary>
    public required DeadLetterKind Kind { get; init; }

    /// <summary>The ID.</summary>
    public required string Id { get; init; }

    /// <summary>The full error text.</summary>
    public required string Error { get; init; }

    /// <summary>The message or the job arguments, as JSON.</summary>
    public required string Body { get; init; }
}
