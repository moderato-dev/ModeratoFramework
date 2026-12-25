using System.Text.Json;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Mail.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Mail.Messaging;

internal sealed class OutboxMailQueue<TModule>(
    IOutbox outbox,
    IMailVault vault,
    MailTemplates templates,
    IAuditRecorder? audit
) : IMailStager
{
    public const string AuditKey = "audit.mail.queued";

    public void Stage(QueuedMail mail, MailKind kind, Type templateType)
    {
        ArgumentNullException.ThrowIfNull(mail);
        if (!templates.Names.Contains(mail.Template))
        {
            throw new InvalidOperationException(
                $"Mail type {templateType.Name} is not registered: "
                + $"add services.AddMailTemplate<{templateType.Name}>().");
        }

        outbox.Publish(new ModuleMailQueued<TModule> { Payload = vault.Protect(JsonSerializer.Serialize(mail)) });
        if (kind == MailKind.Transactional && audit is not null)
        {
            audit.Record(
                AuditKey,
                new Dictionary<string, AuditValue>
                {
                    ["template"] = mail.Template,
                    ["recipient"] = mail.Recipient.Address,
                },
                AuditCategory.Custom);
        }
    }
}
