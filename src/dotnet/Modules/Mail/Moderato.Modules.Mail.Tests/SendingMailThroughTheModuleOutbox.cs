using Moderato.Modules.Mail.Infrastructure.Database;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Jobs.Abstractions;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Mail.Messaging;
using Moderato.Messaging;
using Moderato.Modules.Mail.Application;
using Moderato.Modules.Mail.Tests.Fixtures;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Mail.Tests;

// End to end through AddMailModule and UseMail: the real DI of the module, a real module outbox on SQL Server.
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SendingMailThroughTheModuleOutbox(
    MailDatabase database
) : IClassFixture<MailDatabase>,
    IAsyncLifetime
{
    private const string Address = "tim@example.com";
    private const string Secret = "SECRET-RESET-TOKEN";

    private readonly Transport _transport = new();

    public ValueTask InitializeAsync() => new(database.ExecuteAsync(
        "DELETE FROM mail.FailedMails; DELETE FROM mail.OutboxMessages;"));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_mail_queued_and_saved_waits_encrypted_in_the_outbox_and_is_sent(bool isMultiTenant)
    {
        await using var provider = Build(isMultiTenant);
        using var scope = provider.CreateScope();
        await QueueAsync(scope, isSaved: true);

        var row = Assert.Single(await database.ReadRowsAsync(OutboxQuery));
        Assert.DoesNotContain(Address, row, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, row, StringComparison.Ordinal);
        Assert.DoesNotContain("app.welcome", row, StringComparison.Ordinal);
        var outcome = await SendAsync(scope, PayloadOfRow(row), attempt: 1);

        Assert.Equal(JobOutcomeKind.Succeeded, outcome.Kind);
        Assert.Equal(Address, Assert.Single(_transport.Sent).To);
    }

    [Fact]
    public async Task A_rolled_back_mail_is_never_queued_or_sent()
    {
        await using var provider = Build(isMultiTenant: true);
        using var scope = provider.CreateScope();

        await QueueAsync(scope, isSaved: false);

        Assert.Empty(await database.ReadRowsAsync(OutboxQuery));
        Assert.Empty(_transport.Sent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_failed_mail_is_kept_encrypted_and_the_endpoints_list_resolves(bool isMultiTenant)
    {
        await using var provider = Build(isMultiTenant);
        using var scope = provider.CreateScope();
        await QueueAsync(scope, isSaved: true);
        var payload = PayloadOfRow(Assert.Single(await database.ReadRowsAsync(OutboxQuery)));
        _transport.Failure = new IOException($"rejected {Address} {Secret}");

        var outcome = await SendAsync(scope, payload, attempt: 3);

        Assert.Equal(JobOutcomeKind.Succeeded, outcome.Kind);
        var stored = Assert.Single(await database.ReadRowsAsync("SELECT Template, Payload FROM mail.FailedMails"));
        Assert.DoesNotContain(Address, stored, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, stored, StringComparison.Ordinal);
        Assert.DoesNotContain(
            Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Address))[..12],
            stored,
            StringComparison.Ordinal);
        var listed = await scope.ServiceProvider.GetRequiredService<IFailedMails>()
            .ListAsync(new PageRequest(), TestContext.Current.CancellationToken);
        Assert.Equal("app.welcome", Assert.Single(listed.Items).Template);
    }

    private const string OutboxQuery = "SELECT CONVERT(varchar(max), Body) FROM mail.OutboxMessages";

    private static string PayloadOfRow(string body) =>
        JsonElement.Parse(body).EnumerateObject()
            .Single(p => string.Equals(p.Name, "payload", StringComparison.OrdinalIgnoreCase)).Value.GetString()!;

    private static async Task QueueAsync(IServiceScope scope, bool isSaved)
    {
        var db = scope.ServiceProvider.GetRequiredService<MailDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        scope.ServiceProvider.GetRequiredKeyedService<IMail>("sales")
            .To(MailRecipient.User("u1", Address, "Tim"))
            .UseTemplate(new Welcome(Secret))
            .Queue();
        if (!isSaved)
        {
            await transaction.RollbackAsync(TestContext.Current.CancellationToken);
            return;
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await transaction.CommitAsync(TestContext.Current.CancellationToken);
    }

    private static Task<JobOutcome> SendAsync(IServiceScope scope, string payload, int attempt) =>
        scope.ServiceProvider.GetRequiredService<SendMailJob>().ExecuteAsync(
            new SendMailArgs(payload),
            new JobContext("1", "mail.send", attempt, DateTimeOffset.UnixEpoch),
            TestContext.Current.CancellationToken);

    private ServiceProvider Build(bool isMultiTenant)
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Mail"] = database.ConnectionString,
            ["Moderato:Mail:AppName"] = "Test",
            ["Moderato:Mail:AppUrl"] = "https://app.test",
            ["Moderato:Mail:System:Address"] = "noreply@app.test",
            ["Moderato:Mail:MaxAttempts"] = "3",
        });
        builder.AddMailModule(mail => mail.UsedBy("sales").UseSqlServerConnectionString("Mail"));
        builder.Services.AddMessaging("sales", m =>
        {
            m.UseMail<SalesModule>();
            m.UseEntityFrameworkOutbox<MailDbContext>();
        });
        builder.Services.AddMailTemplate<Welcome>();
        builder.Services.AddSingleton<IMailTransport>(_transport);
        builder.Services.RemoveAll<IJobScheduler>();
        builder.Services.AddSingleton<IJobScheduler, NoJobs>();
        if (isMultiTenant)
            builder.Services.AddSingleton<ITenantContext>(new FixedTenant(new TenantId(Guid.NewGuid())));

        return builder.Services.BuildServiceProvider();
    }

    private sealed class SalesModule;

    private sealed record Welcome(string Link) : IMailTemplate<Welcome>
    {
        public static string Name => "app.welcome";

        public static string Description => "Sent to a new user.";

        public MailContent Render(MailContext context) => new("Welcome", Link);
    }

    private sealed class Transport : IMailTransport
    {
        public string Provider => "test";

        public Exception? Failure { get; set; }

        public List<OutgoingMail> Sent { get; } = [];

        public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
        {
            if (Failure is not null)
                return Task.FromException(Failure);

            Sent.Add(mail);
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTenant(
        TenantId tenant
    ) : ITenantContext
    {
        public TenantId? TenantId => tenant;
    }

    private sealed class NoJobs : IJobScheduler
    {
        public Task<string> EnqueueAsync<TArgs>(TArgs args, JobOptions options, CancellationToken cancellationToken)
            where TArgs : notnull => Task.FromResult("job");

        public Task<string> ScheduleAsync<TArgs>(
            TArgs args,
            DateTimeOffset runAt,
            JobOptions options,
            CancellationToken cancellationToken)
            where TArgs : notnull => Task.FromResult("job");

        public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
