using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Context;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.Tests;

/// <summary>Every log line of a message or job carries the tenant id and, for people, the slug next to it.</summary>
public sealed class LoggingTheTenant
{
    [Fact]
    public void A_restored_message_or_job_logs_the_tenant_id_with_the_slug()
    {
        using var logs = new RecordingLogs();
        using var provider = Provider(logs);
        using var scope = provider.CreateScope();

        using (Restore(scope, new() { [ContextHeaders.TenantId] = TestTenants.Acme }))
            LoggerOf(scope).LogInformation("Handled");
        LoggerOf(scope).LogInformation("After");

        Assert.Equal(
            [("Handled", TestTenants.Acme, "acme"), ("After", null, null)],
            logs.Lines);
    }

    [Fact]
    public void Work_in_host_scope_logs_no_tenant()
    {
        using var logs = new RecordingLogs();
        using var provider = Provider(logs);
        using var scope = provider.CreateScope();

        using (Restore(scope, []))
            LoggerOf(scope).LogInformation("Handled");

        Assert.Equal([("Handled", null, null)], logs.Lines);
    }

    [Fact]
    public void A_tenant_the_catalog_does_not_know_logs_its_id_only()
    {
        using var logs = new RecordingLogs();
        using var provider = Provider(logs);
        using var scope = provider.CreateScope();

        using (Restore(scope, new() { [ContextHeaders.TenantId] = TestTenants.Initech }))
            LoggerOf(scope).LogInformation("Handled");

        Assert.Equal([("Handled", TestTenants.Initech, null)], logs.Lines);
    }

    [Fact]
    public void A_request_logs_the_tenant_from_the_moment_it_is_known()
    {
        using var logs = new RecordingLogs();
        using var provider = Provider(logs);
        using var scope = provider.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<TenantContextAccessor>();
        var logger = LoggerOf(scope);

        using (accessor.BeginLogScope(logger))
        {
            logger.LogInformation("Before");
            accessor.Set(new TenantInfo(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme"));
            logger.LogInformation("Selected");
        }

        Assert.Equal([("Before", null, null), ("Selected", TestTenants.Acme, "acme")], logs.Lines);
    }

    private static ServiceProvider Provider(RecordingLogs logs) =>
        new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(logs))
            .AddModeratoMultiTenancy(new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Moderato:MultiTenancy:Tenants:0:Id"] = TestTenants.Acme,
                    ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
                    ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
                }).Build())
            .BuildServiceProvider(validateScopes: true);

    private static ILogger LoggerOf(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<ILogger<LoggingTheTenant>>();

    private static IDisposable Restore(IServiceScope scope, Dictionary<string, string> headers) =>
        scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(headers, scope.ServiceProvider);

    private sealed class RecordingLogs : ILoggerProvider, ISupportExternalScope, ILogger
    {
        private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

        public List<(string Message, string? TenantId, string? TenantSlug)> Lines { get; } = [];

        public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => _scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var values = new Dictionary<string, string?>();
            _scopes.ForEachScope(
                (scope, found) =>
                {
                    foreach (var (key, value) in scope as IEnumerable<KeyValuePair<string, object?>> ?? [])
                        found[key] = value?.ToString();
                },
                values);
            Lines.Add((
                formatter(state, exception),
                values.GetValueOrDefault("TenantId"),
                values.GetValueOrDefault("TenantSlug")));
        }

        public void Dispose()
        {
        }
    }
}
