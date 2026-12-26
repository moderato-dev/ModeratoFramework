using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Mail.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Mail.Messaging.Tests;

public sealed class QueueingMailThroughTheOutbox
{
    private static readonly MailRecipient Tim = MailRecipient.User("u1", "tim@example.com", "Tim");

    [Fact]
    public void The_mail_waits_in_the_outbox_with_nothing_readable_in_it()
    {
        var outbox = new RecordingOutbox();
        var queue = Queue(outbox, new RecordingAudit());

        queue.Stage(
            Mail(new ResetPassword("https://app/reset/SECRET-TOKEN")),
            MailKind.Transactional,
            typeof(ResetPassword));

        var stored = JsonSerializer.Serialize(outbox.Published.Single(), outbox.Published.Single().GetType());
        Assert.DoesNotContain("tim@example.com", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-TOKEN", stored, StringComparison.Ordinal);
        Assert.DoesNotContain("reset-password", stored, StringComparison.Ordinal);
    }

    [Fact]
    public void The_waiting_mail_can_be_read_again_by_the_vault()
    {
        var outbox = new RecordingOutbox();
        var vault = new DataProtectionMailVault(new EphemeralDataProtectionProvider());
        var queue = new OutboxMailQueue<ResetPassword>(outbox, vault, Templates(), null);

        queue.Stage(Mail(new ResetPassword("link")), MailKind.Transactional, typeof(ResetPassword));

        var payload = ((MailQueuedIntegrationEvent)outbox.Published.Single()).Payload;
        var mail = JsonSerializer.Deserialize<QueuedMail>(vault.Unprotect(payload))!;
        Assert.Equal("tim@example.com", mail.Recipient.Address);
        Assert.Equal("identity.reset-password", mail.Template);
    }

    [Fact]
    public void Mails_of_different_modules_use_the_wire_name_of_their_module() =>
        Assert.Equal("identity.mail-queued.v1", MailQueuedIntegrationEvent.MessageTypeOf("identity"));

    [Fact]
    public void A_transactional_mail_is_audited_with_the_type_and_recipient_but_without_the_content()
    {
        var audit = new RecordingAudit();

        Queue(new RecordingOutbox(), audit)
            .Stage(Mail(new ResetPassword("SECRET-TOKEN")), MailKind.Transactional, typeof(ResetPassword));

        var record = Assert.Single(audit.Recorded);
        Assert.Equal("audit.mail.queued", record.Key);
        Assert.Equal(["recipient", "template"], record.Parameters.Keys.Order());
        Assert.DoesNotContain("SECRET-TOKEN", string.Join(' ', record.Parameters.Values), StringComparison.Ordinal);
    }

    [Fact]
    public void A_notification_mail_is_not_audited()
    {
        var audit = new RecordingAudit();

        Queue(new RecordingOutbox(), audit)
            .Stage(Mail(new ResetPassword("x")), MailKind.Notification, typeof(ResetPassword));

        Assert.Empty(audit.Recorded);
    }

    [Fact]
    public void A_mail_type_that_is_not_registered_is_refused_when_queueing()
    {
        var queue = new OutboxMailQueue<ResetPassword>(
            new RecordingOutbox(),
            new DataProtectionMailVault(new EphemeralDataProtectionProvider()),
            new MailTemplates([]),
            null);

        var failure = Assert.Throws<InvalidOperationException>(
            () => queue.Stage(Mail(new ResetPassword("x")), MailKind.Transactional, typeof(ResetPassword)));

        Assert.Contains("AddMailTemplate", failure.Message, StringComparison.Ordinal);
    }

    private static OutboxMailQueue<ResetPassword> Queue(RecordingOutbox outbox, IAuditRecorder audit) =>
        new(outbox, new DataProtectionMailVault(new EphemeralDataProtectionProvider()), Templates(), audit);

    private static MailTemplates Templates() => new(
        [new MailTemplateRegistration(ResetPassword.Name, typeof(ResetPassword), null)]);

    private static QueuedMail Mail(ResetPassword model) => new(
        ResetPassword.Name,
        JsonSerializer.Serialize(model),
        Tim,
        MailSender.System,
        DateTimeOffset.UnixEpoch);

    private sealed record ResetPassword(string Link) : IMailTemplate<ResetPassword>
    {
        public static string Name => "identity.reset-password";

        public static string Description => "A user asked to reset the password.";

        public MailContent Render(MailContext context) => new("Reset", Link);
    }

    private sealed class RecordingOutbox : IOutbox
    {
        public List<IIntegrationEvent> Published { get; } = [];

        public void Publish<TEvent>(TEvent integrationEvent, string? partitionKey)
            where TEvent : class, IIntegrationEvent => Published.Add(integrationEvent);
    }

    private sealed class RecordingAudit : IAuditRecorder
    {
        public List<(string Key, IReadOnlyDictionary<string, AuditValue> Parameters)> Recorded { get; } = [];

        public void Record(
            string key,
            IReadOnlyDictionary<string, AuditValue>? parameters = null,
            AuditCategory category = AuditCategory.Custom,
            AuditSubject? subject = null) => Recorded.Add((key, parameters ?? new Dictionary<string, AuditValue>()));

        public Task RecordAndSaveAsync(
            string key,
            IReadOnlyDictionary<string, AuditValue>? parameters = null,
            AuditCategory category = AuditCategory.Custom,
            AuditSubject? subject = null,
            CancellationToken cancellationToken = default)
        {
            Record(key, parameters, category, subject);
            return Task.CompletedTask;
        }

        public Task RecordCurrentScopeAndSaveAsync(
            string entityType,
            string? entityId = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
