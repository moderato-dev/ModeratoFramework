namespace Moderato.Modules.NotificationTemplates.Domain;

// A change adds a version and changes none: the highest number is the text in use. Without a title and body the
// layer went back to the text below it.
internal sealed class TemplateTextVersion
{
    public const int LanguageMaxLength = 16;
    public const int ChannelMaxLength = 32;
    public const int TypeKeyMaxLength = 190;
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 2_000;

    public Guid Id { get; init; }

    // Null: the platform.
    public Guid? TenantId { get; init; }

    public required string TypeKey { get; init; }

    public required string Channel { get; init; }

    public required string Language { get; init; }

    public long Number { get; init; }

    public string? Title { get; init; }

    public string? Body { get; init; }

    public DateTimeOffset ChangedAt { get; init; }

    public string? ChangedBy { get; init; }

    public string AuditId => $"{TypeKey}/{Channel}/{Language}";
}
