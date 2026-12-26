using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Moderato.Modules.NotificationTemplates.Domain;

namespace Moderato.Modules.NotificationTemplates.Application;

// Where the text in use comes from.
[JsonConverter(typeof(JsonStringEnumConverter<TemplateTextOrigin>))]
internal enum TemplateTextOrigin
{
    Original,

    Platform,

    Tenant,
}

internal sealed record TemplateTextListResponse
{
    // The languages a text can be changed in.
    public required IReadOnlyList<string> Languages { get; init; }

    public required IReadOnlyList<TemplateTextListItem> Types { get; init; }
}

internal sealed record TemplateTextListItem
{
    public required string TypeKey { get; init; }

    public required string Name { get; init; }

    // When the notification is sent.
    public required string Description { get; init; }

    public required bool CanEdit { get; init; }

    // A text per channel: app, mail, push.
    public required IReadOnlyList<TemplateTextChannelItem> Channels { get; init; }
}

internal sealed record TemplateTextChannelItem
{
    public required string Channel { get; init; }

    // The languages with a text of this level.
    public required IReadOnlyList<string> ChangedLanguages { get; init; }
}

internal sealed record TemplateTextResponse
{
    public required string TypeKey { get; init; }

    public required string Name { get; init; }

    // When the notification is sent.
    public required string Description { get; init; }

    public required string Channel { get; init; }

    public required IReadOnlyList<string> Channels { get; init; }

    public required string Language { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    public required bool CanEdit { get; init; }

    // The title in use.
    public required string Title { get; init; }

    // The Markdown in use.
    public required string Body { get; init; }

    public required TemplateTextOrigin Origin { get; init; }

    // The text in use no longer fits the notification of this release: the original is sent.
    public required bool IsOutdated { get; init; }

    public required string OriginalTitle { get; init; }

    public required string OriginalBody { get; init; }

    // The version of this level; 0: never changed.
    public required long Version { get; init; }

    // What the text can use between {{ }}.
    public required IReadOnlyList<TemplateTextField> Fields { get; init; }
}

internal sealed record TemplateTextField
{
    public required string Name { get; init; }

    public required string Type { get; init; }
}

internal sealed record TemplateTextRequest
{
    // One line with placeholders.
    [MaxLength(TemplateTextVersion.TitleMaxLength)]
    public required string Title { get; init; }

    // Markdown with placeholders; no HTML.
    [MaxLength(TemplateTextVersion.BodyMaxLength)]
    public required string Body { get; init; }
}

internal sealed record TemplateTextVersionItem
{
    public required long Version { get; init; }

    // Null: from here the original text was used again.
    public string? Title { get; init; }

    public string? Body { get; init; }

    public required DateTimeOffset ChangedAt { get; init; }

    // The name of the admin, or the ID when the name is unknown.
    public string? ChangedBy { get; init; }
}

internal sealed record TemplatePreviewResponse
{
    public required string Title { get; init; }

    public required string Body { get; init; }
}
