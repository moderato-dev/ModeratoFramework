using System.Text.Json;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>The mail types of the app by name; filled by <c>services.AddMailTemplate&lt;T&gt;()</c>.</summary>
public sealed class MailTemplates
{
    private readonly Dictionary<string, (Type Type, TimeSpan? Latest)> _byName;

    internal MailTemplates(IEnumerable<MailTemplateRegistration> registrations) =>
        _byName = registrations.ToDictionary(r => r.Name, r => (r.Type, r.LatestSendTime), StringComparer.Ordinal);

    /// <summary>The names of the registered mail types.</summary>
    public IReadOnlyCollection<string> Names => _byName.Keys;

    internal IMailTemplate Read(QueuedMail mail)
    {
        if (!_byName.TryGetValue(mail.Template, out var entry))
            throw new InvalidOperationException($"Mail type '{mail.Template}' is not registered.");

        return (IMailTemplate?)JsonSerializer.Deserialize(mail.Model, entry.Type)
            ?? throw new InvalidOperationException($"The model of mail type '{mail.Template}' is empty.");
    }
}

internal sealed record MailTemplateRegistration(string Name, Type Type, TimeSpan? LatestSendTime);
