namespace Moderato.Modules.Mail.Infrastructure.Database;

// The payload is the encrypted mail: no mail data in any other column.
internal sealed class FailedMailRow
{
    public Guid Id { get; set; }

    public string Template { get; set; } = "";

    public DateTimeOffset FailedAt { get; set; }

    public string Error { get; set; } = "";

    public Guid? TenantId { get; set; }

    public string Payload { get; set; } = "";
}
