namespace Moderato.Modules.MailTemplates.Domain;

// A change adds a version and changes none: the highest number is the text in use. Without a subject and body the
// layer went back to the text below it.
internal sealed class MailTextVersion
{
    public const int LanguageMaxLength = 16;
    public const int MailTypeMaxLength = 190;
    public const int SubjectMaxLength = 200;
    public const int BodyMaxLength = 20_000;

    public Guid Id { get; init; }

    // Null: the platform.
    public Guid? TenantId { get; init; }

    public required string MailType { get; init; }

    public required string Language { get; init; }

    public long Number { get; init; }

    public string? Subject { get; init; }

    public string? Body { get; init; }

    public DateTimeOffset ChangedAt { get; init; }

    public string? ChangedBy { get; init; }

    public string AuditId => $"{MailType}/{Language}";
}
