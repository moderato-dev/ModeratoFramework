namespace Moderato.Mail.Abstractions.Tests;

public sealed class BuildingAMail
{
    private static readonly MailRecipient Tim = MailRecipient.User("u1", "tim@example.com", "Tim");
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void It_queues_the_mail_with_everything_it_needs_to_be_sent()
    {
        var queue = new RecordingQueue();
        var tenant = Guid.NewGuid();

        new MailBuilder(queue, new FixedClock(Now), tenant, Tim)
            .UseTemplate(new ResetPassword("https://app/reset/abc"))
            .From(MailSender.Named("support"))
            .InLanguage("nl")
            .Queue();

        var mail = Assert.Single(queue.Staged).Mail;
        Assert.Equal("identity.reset-password", mail.Template);
        Assert.Contains("https://app/reset/abc", mail.Model, StringComparison.Ordinal);
        Assert.Equal(Tim, mail.Recipient);
        Assert.Equal("support", mail.Sender.Profile);
        Assert.Equal("nl", mail.Language);
        Assert.Equal(tenant, mail.TenantId);
        Assert.Equal(Now, mail.QueuedAt);
    }

    [Fact]
    public void A_mail_type_with_a_latest_send_time_gets_its_deadline()
    {
        var queue = new RecordingQueue();

        new MailBuilder(queue, new FixedClock(Now), null, Tim).UseTemplate(new ResetPassword("x")).Queue();

        Assert.Equal(Now.AddHours(1), queue.Staged.Single().Mail.LatestSendAt);
    }

    [Fact]
    public void A_mail_type_without_a_latest_send_time_has_no_deadline()
    {
        var queue = new RecordingQueue();

        new MailBuilder(queue, new FixedClock(Now), null, Tim).UseTemplate(new Digest()).Queue();

        Assert.Null(queue.Staged.Single().Mail.LatestSendAt);
        Assert.Equal(MailKind.Notification, queue.Staged.Single().Kind);
    }

    [Fact]
    public void It_is_sent_from_the_system_profile_unless_a_sender_is_chosen()
    {
        var queue = new RecordingQueue();

        new MailBuilder(queue, new FixedClock(Now), null, Tim).UseTemplate(new Digest()).Queue();

        Assert.Equal(MailSender.System, queue.Staged.Single().Mail.Sender);
    }

    [Fact]
    public void A_mail_without_a_mail_type_cannot_be_queued() =>
        Assert.Throws<InvalidOperationException>(
            () => new MailBuilder(new RecordingQueue(), new FixedClock(Now), null, Tim).Queue());

    private sealed record ResetPassword(string Link) : IMailTemplate<ResetPassword>
    {
        public static string Name => "identity.reset-password";

        public static string Description => "A user asked to reset the password.";

        public static TimeSpan? LatestSendTime => TimeSpan.FromHours(1);

        public MailContent Render(MailContext context) => new("Reset", Link);
    }

    private sealed record Digest : IMailTemplate<Digest>
    {
        public static string Name => "notifications.digest";

        public static string Description => "The summary of notifications.";

        public static MailKind Kind => MailKind.Notification;

        public MailContent Render(MailContext context) => new("Digest", "Nothing new");
    }

    private sealed class RecordingQueue : IMailStager
    {
        public List<(QueuedMail Mail, MailKind Kind)> Staged { get; } = [];

        public void Stage(QueuedMail mail, MailKind kind, Type templateType) => Staged.Add((mail, kind));
    }

    private sealed class FixedClock(
        DateTimeOffset now
    ) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
