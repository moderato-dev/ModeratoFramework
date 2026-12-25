using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Api;

/// <summary>Where the text in use comes from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MailTextOrigin>))]
internal enum MailTextOrigin
{
    /// <summary>The text of the app.</summary>
    Original,

    /// <summary>Changed by the platform.</summary>
    Platform,

    /// <summary>Changed by the tenant.</summary>
    Tenant,
}

internal sealed record MailTextListResponse
{
    /// <summary>The languages a text can be changed in.</summary>
    public required IReadOnlyList<string> Languages { get; init; }

    public required IReadOnlyList<MailTextListItem> Mails { get; init; }
}

internal sealed record MailTextListItem
{
    public required string MailType { get; init; }

    public required string Name { get; init; }

    /// <summary>When the mail is sent, or its goal.</summary>
    public required string Description { get; init; }

    public required bool CanEdit { get; init; }

    /// <summary>The languages with a text of this level.</summary>
    public required IReadOnlyList<string> ChangedLanguages { get; init; }
}

internal sealed record MailTextResponse
{
    public required string MailType { get; init; }

    public required string Name { get; init; }

    /// <summary>When the mail is sent, or its goal.</summary>
    public required string Description { get; init; }

    public required string Language { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    public required bool CanEdit { get; init; }

    /// <summary>The subject in use.</summary>
    public required string Subject { get; init; }

    /// <summary>The Markdown in use.</summary>
    public required string Body { get; init; }

    public required MailTextOrigin Origin { get; init; }

    /// <summary>The text in use no longer fits the mail of this release: the original is sent.</summary>
    public required bool IsOutdated { get; init; }

    public required string OriginalSubject { get; init; }

    public required string OriginalBody { get; init; }

    /// <summary>The version of this level; 0: never changed.</summary>
    public required long Version { get; init; }

    /// <summary>What the text can use between <c>{{ }}</c>.</summary>
    public required IReadOnlyList<MailTextField> Fields { get; init; }
}

internal sealed record MailTextField
{
    public required string Name { get; init; }

    public required string Type { get; init; }

    /// <summary>The fields of this field, or of one item of a list.</summary>
    public required IReadOnlyList<MailTextField> Fields { get; init; }
}

internal sealed record MailTextRequest
{
    /// <summary>One line with placeholders.</summary>
    [MaxLength(MailTextVersion.SubjectMaxLength)]
    public required string Subject { get; init; }

    /// <summary>Markdown with placeholders; no HTML.</summary>
    [MaxLength(MailTextVersion.BodyMaxLength)]
    public required string Body { get; init; }
}

internal sealed record MailTextVersionItem
{
    public required long Version { get; init; }

    /// <summary>Null: from here the original text was used again.</summary>
    public string? Subject { get; init; }

    public string? Body { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }

    /// <summary>The name of the admin, or the ID when the name is unknown.</summary>
    public string? ChangedBy { get; init; }
}

internal sealed record MailPreviewResponse
{
    public required string Subject { get; init; }

    /// <summary>The whole mail as HTML.</summary>
    public required string Html { get; init; }

    /// <summary>The plain text version.</summary>
    public required string Text { get; init; }
}
