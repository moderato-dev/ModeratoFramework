using System.Text.Json;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>The mail types of the app by name; filled by <c>services.AddMailTemplate&lt;T&gt;()</c>.</summary>
public sealed class MailTemplates
{
    private readonly Dictionary<string, MailTemplateRegistration> _byName;

    internal MailTemplates(IEnumerable<MailTemplateRegistration> registrations) =>
        _byName = registrations.ToDictionary(r => r.Name, StringComparer.Ordinal);

    /// <summary>The names of the registered mail types.</summary>
    public IReadOnlyCollection<string> Names => _byName.Keys;

    // The registered mail types, for the templates package and editors.
    internal IReadOnlyCollection<MailTemplateRegistration> Registrations => _byName.Values;

    internal MailTemplateRegistration? Find(string name) => _byName.GetValueOrDefault(name);

    internal MailTemplateRegistration? Find(Type type) =>
        _byName.Values.FirstOrDefault(registration => registration.Type == type);

    internal IMailTemplate Read(QueuedMail mail)
    {
        if (!_byName.TryGetValue(mail.Template, out var entry))
            throw new InvalidOperationException($"Mail type '{mail.Template}' is not registered.");

        return (IMailTemplate?)JsonSerializer.Deserialize(mail.Model, entry.Type)
            ?? throw new InvalidOperationException($"The model of mail type '{mail.Template}' is empty.");
    }
}

internal sealed record MailTemplateRegistration(
    string Name,
    Type Type,
    TimeSpan? LatestSendTime,
    MailKind Kind = MailKind.Transactional,
    bool IsRequired = false,
    string Description = "",
    IMailTemplate? Sample = null
);
