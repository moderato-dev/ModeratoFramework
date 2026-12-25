using System.Text.Json;

namespace Moderato.Mail.Messaging.Tests;

public sealed class TranslatingTheAuditKey
{
    [Theory]
    [InlineData("en")]
    [InlineData("nl")]
    [InlineData("fr")]
    [InlineData("de")]
    public void The_queued_mail_audit_key_has_a_text_with_template_and_recipient_in_every_language(string language)
    {
        using var stream = typeof(MailMessaging).Assembly.GetManifestResourceStream($"locales/{language}.json");
        Assert.NotNull(stream);

        using var reader = new StreamReader(stream);
        var text = JsonElement.Parse(reader.ReadToEnd()).GetProperty(OutboxMailQueue<object>.AuditKey).GetString();

        Assert.Contains("{template}", text, StringComparison.Ordinal);
        Assert.Contains("{recipient}", text, StringComparison.Ordinal);
    }
}
