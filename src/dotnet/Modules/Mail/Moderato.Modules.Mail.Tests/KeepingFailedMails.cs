using Moderato.Modules.Mail.Infrastructure.Database;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.Contracts;
using Moderato.Jobs.Abstractions;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Mail.Application;
using Moderato.Modules.Mail.Tests.Fixtures;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Modules.Mail.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class KeepingFailedMails(
    MailDatabase database
) : IClassFixture<MailDatabase>,
    IAsyncLifetime
{
    private const string Address = "tim@example.com";
    private const string Secret = "SECRET-RESET-TOKEN";

    private readonly RecordingJobs _jobs = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero));
    private readonly Transport _transport = new();

    public ValueTask InitializeAsync() => new(database.ExecuteAsync("DELETE FROM mail.FailedMails;"));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_mail_is_retried_until_the_last_attempt()
    {
        using var scope = Scope(tenant: null);

        await Assert.ThrowsAsync<MailSendException>(() => RunAsync(scope, Payload(), attempt: 2));

        Assert.Empty(await database.ReadRowsAsync("SELECT Id FROM mail.FailedMails"));
    }

    [Fact]
    public async Task After_the_last_attempt_the_failed_mail_is_kept_without_any_readable_mail_data()
    {
        using var scope = Scope(tenant: null);

        var outcome = await RunAsync(scope, Payload(), attempt: 3);

        Assert.Equal(JobOutcomeKind.Succeeded, outcome.Kind);
        var row = Assert.Single(await database.ReadRowsAsync(
            "SELECT Template, Error, Payload FROM mail.FailedMails"));
        Assert.StartsWith(
            "app.welcome|Sending mail 'app.welcome' failed (IOException).|",
            row,
            StringComparison.Ordinal);
        Assert.DoesNotContain(Address, row, StringComparison.Ordinal);
        Assert.DoesNotContain(Secret, row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_list_shows_type_time_and_error_never_the_content()
    {
        using var scope = Scope(tenant: null);
        await SucceedAsync(scope, Payload(), attempt: 3);

        var item = Assert.Single((await scope.ServiceProvider.GetRequiredService<IFailedMails>()
            .ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items);

        Assert.Equal("app.welcome", item.Template);
        Assert.Equal(_time.GetUtcNow(), item.FailedAt);
        Assert.DoesNotContain(Address, JsonSerializer.Serialize(item), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Send_again_queues_the_stored_mail_and_removes_it_from_the_list()
    {
        using var scope = Scope(tenant: null);
        var payload = Payload();
        await SucceedAsync(scope, payload, attempt: 3);
        var failed = scope.ServiceProvider.GetRequiredService<IFailedMails>();
        var id = (await failed.ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items.Single().Id;

        var found = await failed.SendAgainAsync(id, TestContext.Current.CancellationToken);

        Assert.True(found);
        Assert.Equal(payload, Assert.Single(_jobs.Enqueued).Payload);
        Assert.Empty((await failed.ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items);
        Assert.False(await failed.SendAgainAsync(id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Delete_removes_the_failed_mail()
    {
        using var scope = Scope(tenant: null);
        await SucceedAsync(scope, Payload(), attempt: 3);
        var failed = scope.ServiceProvider.GetRequiredService<IFailedMails>();
        var id = (await failed.ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items.Single().Id;

        Assert.True(await failed.DeleteAsync(id, TestContext.Current.CancellationToken));

        Assert.Empty((await failed.ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items);
        Assert.Empty(_jobs.Enqueued);
    }

    [Fact]
    public async Task A_tenant_sees_only_its_own_failed_mails_and_the_host_those_of_no_tenant()
    {
        var acme = new TenantId(Guid.NewGuid());
        using var acmeScope = Scope(acme);
        using var hostScope = Scope(tenant: null);
        await SucceedAsync(acmeScope, Payload(acme.Value), attempt: 3);
        await SucceedAsync(hostScope, Payload(), attempt: 3);
        var ofAcme = acmeScope.ServiceProvider.GetRequiredService<IFailedMails>();
        var ofHost = hostScope.ServiceProvider.GetRequiredService<IFailedMails>();

        var seenByAcme = Assert.Single(
            (await ofAcme.ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items);
        var seenByHost = Assert.Single(
            (await ofHost.ListAsync(new PageRequest(), TestContext.Current.CancellationToken)).Items);

        Assert.NotEqual(seenByAcme.Id, seenByHost.Id);
        Assert.False(await ofAcme.DeleteAsync(seenByHost.Id, TestContext.Current.CancellationToken));
        Assert.False(await ofHost.SendAgainAsync(seenByAcme.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Failed_mails_are_removed_after_the_period_the_app_sets()
    {
        using var scope = Scope(tenant: null);
        await SucceedAsync(scope, Payload(), attempt: 3);
        _time.Advance(TimeSpan.FromDays(31));
        await SucceedAsync(scope, Payload(), attempt: 3);

        var job = scope.ServiceProvider.GetRequiredService<CleanUpFailedMailsJob>();
        var outcome = await job.ExecuteAsync(
            new CleanUpFailedMailsArgs(),
            Context(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(JobOutcomeKind.Succeeded, outcome.Kind);

        Assert.Single(await database.ReadRowsAsync("SELECT Id FROM mail.FailedMails"));
    }

    [Fact]
    public async Task A_throttled_mail_is_scheduled_for_later_without_failing()
    {
        using var scope = Scope(tenant: null, maxPerMinute: 1);
        _transport.Failure = null;
        await SucceedAsync(scope, Payload(), attempt: 1);

        var outcome = await RunAsync(scope, Payload(), attempt: 1);

        Assert.Equal(JobOutcomeKind.Succeeded, outcome.Kind);
        Assert.Single(_jobs.Scheduled);
        Assert.Equal(_time.GetUtcNow().AddMinutes(1), _jobs.Scheduled.Single().RunAt);
    }

    private static JobContext Context(int attempt) => new("1", "mail.send", attempt, DateTimeOffset.UnixEpoch);

    private static async Task SucceedAsync(IServiceScope scope, string payload, int attempt) =>
        Assert.Equal(JobOutcomeKind.Succeeded, (await RunAsync(scope, payload, attempt)).Kind);

    private static Task<JobOutcome> RunAsync(IServiceScope scope, string payload, int attempt) =>
        scope.ServiceProvider.GetRequiredService<SendMailJob>()
            .ExecuteAsync(new SendMailArgs(payload), Context(attempt), TestContext.Current.CancellationToken);

    private string Payload(Guid? tenantId = null)
    {
        var mail = new QueuedMail(
            "app.welcome",
            JsonSerializer.Serialize(new Welcome(Secret)),
            MailRecipient.User("u1", Address, "Tim"),
            MailSender.System,
            _time.GetUtcNow())
        { TenantId = tenantId };
        return new Vault().Protect(JsonSerializer.Serialize(mail));
    }

    private ServiceScope Scope(TenantId? tenant, int maxPerMinute = 0)
    {
        _transport.Failure = new IOException($"rejected {Address} {Secret}");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddDbContext<MailDbContext>(o => o.UseSqlServer(database.ConnectionString));
        services.AddModeratoMail(configure: o =>
        {
            o.AppName = "Test";
            o.AppUrl = new Uri("https://app.test");
            o.System = new SenderProfile("noreply@app.test");
            o.MaxAttempts = 3;
            o.MaxMailsPerMinute = maxPerMinute;
        });
        services.AddSingleton<IMailVault, Vault>();
        services.AddSingleton<IMailTransport>(_transport);
        services.AddMailTemplate<Welcome>();
        services.AddSingleton<IJobScheduler>(_jobs);
        services.AddSingleton<ITenantContext>(new FixedTenant(tenant));
        services.AddScoped<FailedMails>();
        services.AddScoped<IFailedMails>(p => p.GetRequiredService<FailedMails>());
        services.AddScoped<IFailedMailStore>(p => p.GetRequiredService<FailedMails>());
        services.AddScoped<SendMailJob>();
        services.AddScoped<CleanUpFailedMailsJob>();
        var provider = services.BuildServiceProvider();
        return new ServiceScope(provider, provider.CreateScope());
    }

    private sealed class ServiceScope(
        ServiceProvider root,
        IServiceScope scope
    ) : IServiceScope
    {
        public IServiceProvider ServiceProvider => scope.ServiceProvider;

        public void Dispose()
        {
            scope.Dispose();
            root.Dispose();
        }
    }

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

        public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken) =>
            Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }

    private sealed class Vault : IMailVault
    {
        public string Protect(string plain) =>
            "enc:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(plain));

        public string Unprotect(string protectedText) =>
            System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(protectedText[4..]));
    }

    private sealed class FixedTenant(
        TenantId? tenant
    ) : ITenantContext
    {
        public TenantId? TenantId => tenant;
    }

    private sealed class RecordingJobs : IJobScheduler
    {
        public List<SendMailArgs> Enqueued { get; } = [];

        public List<(SendMailArgs Args, DateTimeOffset RunAt)> Scheduled { get; } = [];

        public Task<string> EnqueueAsync<TArgs>(TArgs args, JobOptions options, CancellationToken cancellationToken)
            where TArgs : notnull
        {
            Enqueued.Add((SendMailArgs)(object)args);
            return Task.FromResult("job");
        }

        public Task<string> ScheduleAsync<TArgs>(
            TArgs args,
            DateTimeOffset runAt,
            JobOptions options,
            CancellationToken cancellationToken)
            where TArgs : notnull
        {
            Scheduled.Add(((SendMailArgs)(object)args, runAt));
            return Task.FromResult("job");
        }

        public Task<bool> CancelAsync(string jobId, CancellationToken cancellationToken) => Task.FromResult(false);
    }
}
