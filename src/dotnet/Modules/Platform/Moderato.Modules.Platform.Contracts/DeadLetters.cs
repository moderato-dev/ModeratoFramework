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
