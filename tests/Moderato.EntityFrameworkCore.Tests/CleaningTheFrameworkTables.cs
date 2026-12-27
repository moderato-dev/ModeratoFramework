using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Moderato.EntityFrameworkCore.Tests;

public sealed class CleaningTheFrameworkTables
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);

    private readonly ObservedTime _time = new(Now);
    private readonly Channel<(TimeSpan Retention, DateTimeOffset At)> _runs =
        Channel.CreateUnbounded<(TimeSpan Retention, DateTimeOffset At)>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_hour_the_tables_are_cleaned_with_the_default_periods()
    {
        using var host = await StartAsync([]);

        Assert.Equal((TimeSpan.FromDays(30), Now.AddHours(1)), await NextRunAsync(TimeSpan.FromHours(1)));
        Assert.Equal((TimeSpan.FromDays(30), Now.AddHours(2)), await NextRunAsync(TimeSpan.FromHours(1)));
    }

    [Fact]
    public async Task The_periods_come_from_the_settings()
    {
        using var host = await StartAsync(new()
        {
            [Key(nameof(ModuleTablesOptions.CleanupInterval))] = "00:10:00",
            [Key(nameof(ModuleTablesOptions.InboxRetention))] = "7.00:00:00",
        });

        Assert.Equal((TimeSpan.FromDays(7), Now.AddMinutes(10)), await NextRunAsync(TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public async Task A_table_that_fails_does_not_stop_the_others_or_the_next_run()
    {
        using var host = await StartAsync(
            [],
            services => services.AddModuleTableCleanup<NotesDbContext>(
                (_, _, _, _) => throw new InvalidOperationException("The database is away.")));

        Assert.Equal(Now.AddHours(1), (await NextRunAsync(TimeSpan.FromHours(1))).At);
        Assert.Equal(Now.AddHours(2), (await NextRunAsync(TimeSpan.FromHours(1))).At);
    }

    [Fact]
    public async Task A_host_that_stops_during_a_clean_up_stops_without_an_error()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var host = await StartAsync(
            [],
            services => services.AddModuleTableCleanup<NotesDbContext>(async (_, _, _, ct) =>
            {
                started.SetResult();
                await Task.Delay(Timeout.Infinite, ct).ContinueWith(_ => { }, TaskScheduler.Default);
                throw new CancelledCommandException();
            }));
        _time.Advance(TimeSpan.FromHours(1));
        await started.Task.WaitAsync(Token);

        Assert.Null(await Record.ExceptionAsync(() => host.StopAsync(Token)));
    }

    [Theory]
    [InlineData(nameof(ModuleTablesOptions.CleanupInterval), "00:00:00")]
    [InlineData(nameof(ModuleTablesOptions.CleanupInterval), "2.00:00:00")]
    [InlineData(nameof(ModuleTablesOptions.InboxRetention), "00:00:00")]
    public async Task A_period_that_makes_no_sense_stops_the_start(string setting, string value)
    {
        var error = await Assert.ThrowsAsync<OptionsValidationException>(
            () => StartAsync(new() { [Key(setting)] = value }));

        Assert.Contains(Key(setting), error.Message, StringComparison.Ordinal);
    }

    private static string Key(string setting) => ConfigurationPath.Combine(ModuleTablesOptions.Section, setting);

    private async Task<(TimeSpan Retention, DateTimeOffset At)> NextRunAsync(TimeSpan interval)
    {
        _time.Advance(interval);
        return await _runs.Reader.ReadAsync(Token);
    }

    private async Task<IHost> StartAsync(
        Dictionary<string, string?> settings,
        Action<IServiceCollection>? first = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddSingleton<TimeProvider>(_time);
        builder.Services.AddDbContext<NotesDbContext>(options => options.UseSqlServer("Server=unused"));
        first?.Invoke(builder.Services);
        builder.Services.AddModuleTableCleanup<NotesDbContext>((_, options, now, _) =>
        {
            _runs.Writer.TryWrite((options.InboxRetention, now));
            return Task.CompletedTask;
        });
        var host = builder.Build();
        await host.StartAsync(Token);
        await _time.TimerCreated.WaitAsync(Token);
        return host;
    }

    // The host does not wait for a background service: time that passes before its timer exists is lost.
    private sealed class ObservedTime(
        DateTimeOffset start
    ) : FakeTimeProvider(start)
    {
        private readonly TaskCompletionSource _timerCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task TimerCreated => _timerCreated.Task;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            _timerCreated.TrySetResult();
            return timer;
        }
    }

    // What SqlClient can throw for a cancelled command.
    [SuppressMessage("Design", "CA1032", Justification = "Only thrown by this test.")]
    private sealed class CancelledCommandException() : DbException("Operation cancelled by user.");

    private sealed class NotesDbContext(
        DbContextOptions<NotesDbContext> options
    ) : DbContext(options);
}
