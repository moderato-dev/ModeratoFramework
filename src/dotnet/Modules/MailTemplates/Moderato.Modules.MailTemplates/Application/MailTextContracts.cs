using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Application;

// Where the text in use comes from.
[JsonConverter(typeof(JsonStringEnumConverter<MailTextOrigin>))]
internal enum MailTextOrigin
{
    Original,

    Platform,

    Tenant,
}

internal sealed record MailTextListResponse
{
    // The languages a text can be changed in.
    public required IReadOnlyList<string> Languages { get; init; }

    public required IReadOnlyList<MailTextListItem> Mails { get; init; }
}

internal sealed record MailTextListItem
{
    public required string MailType { get; init; }

    public required string Name { get; init; }

    // When the mail is sent, or its goal.
    public required string Description { get; init; }

    public required bool CanEdit { get; init; }

    // The languages with a text of this level.
    public required IReadOnlyList<string> ChangedLanguages { get; init; }
}

internal sealed record MailTextResponse
{
    public required string MailType { get; init; }

    public required string Name { get; init; }

    // When the mail is sent, or its goal.
    public required string Description { get; init; }

    public required string Language { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    public required bool CanEdit { get; init; }

    // The subject in use.
    public required string Subject { get; init; }

    // The Markdown in use.
    public required string Body { get; init; }

    public required MailTextOrigin Origin { get; init; }

    // The text in use no longer fits the mail of this release: the original is sent.
    public required bool IsOutdated { get; init; }

    public required string OriginalSubject { get; init; }

    public required string OriginalBody { get; init; }

    // The version of this level; 0: never changed.
    public required long Version { get; init; }

    // What the text can use between {{ }}.
    public required IReadOnlyList<MailTextField> Fields { get; init; }
}

internal sealed record MailTextField
{
    public required string Name { get; init; }

    public required string Type { get; init; }

    // The fields of this field, or of one item of a list.
    public required IReadOnlyList<MailTextField> Fields { get; init; }
}

internal sealed record MailTextRequest
{
    // One line with placeholders.
    [MaxLength(MailTextVersion.SubjectMaxLength)]
    public required string Subject { get; init; }

    // Markdown with placeholders; no HTML.
    [MaxLength(MailTextVersion.BodyMaxLength)]
    public required string Body { get; init; }
}

internal sealed record MailTextVersionItem
{
    public required long Version { get; init; }

    // Null: from here the original text was used again.
    public string? Subject { get; init; }

    public string? Body { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }

    // The name of the admin, or the ID when the name is unknown.
    public string? ChangedBy { get; init; }
}

internal sealed record MailPreviewResponse
{
    public required string Subject { get; init; }

    // The whole mail as HTML.
    public required string Html { get; init; }

    // The plain text version.
    public required string Text { get; init; }
}
