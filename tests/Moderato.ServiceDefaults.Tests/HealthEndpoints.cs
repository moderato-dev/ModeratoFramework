using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Moderato.ServiceDefaults.Tests;

public sealed class HealthEndpoints
{
    private static async Task<(int Status, string Body)> GetAsync(TestHost host, string path)
    {
        using var response = await host.CreateClient().GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);
        return (
            (int)response.StatusCode,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Live_answers_healthy_without_running_any_check()
    {
        await using var host = await TestHost.StartAsync(build: builder =>
            builder.Services.AddHealthChecks().AddReadinessCheck<DatabaseDown>("database"));

        var (status, body) = await GetAsync(host, ModeratoHealth.LivePath);

        Assert.Equal(200, status);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Ready_is_healthy_when_no_module_registered_a_check()
    {
        await using var host = await TestHost.StartAsync();

        var (status, body) = await GetAsync(host, ModeratoHealth.ReadyPath);

        Assert.Equal(200, status);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Ready_fails_with_503_when_a_readiness_check_fails()
    {
        await using var host = await TestHost.StartAsync(build: builder =>
            builder.Services.AddHealthChecks().AddReadinessCheck<DatabaseDown>("database"));

        var (status, _) = await GetAsync(host, ModeratoHealth.ReadyPath);

        Assert.Equal(503, status);
    }

    [Fact]
    public async Task Details_of_a_failing_check_are_never_in_the_response()
    {
        await using var host = await TestHost.StartAsync(build: builder =>
            builder.Services.AddHealthChecks().AddReadinessCheck<DatabaseDown>("database"));

        var (_, body) = await GetAsync(host, ModeratoHealth.ReadyPath);

        Assert.Equal("Unhealthy", body);
    }

    [Fact]
    public async Task A_delegate_check_can_be_registered_for_readiness()
    {
        await using var host = await TestHost.StartAsync(build: builder =>
            builder.Services.AddHealthChecks().AddReadinessCheck(
                "broker",
                _ => Task.FromResult(HealthCheckResult.Degraded("slow"))));

        var (status, body) = await GetAsync(host, ModeratoHealth.ReadyPath);

        Assert.Equal(200, status);
        Assert.Equal("Degraded", body);
    }

    [Fact]
    public async Task A_check_without_the_ready_tag_does_not_decide_readiness()
    {
        await using var host = await TestHost.StartAsync(build: builder =>
            builder.Services.AddHealthChecks().AddCheck<DatabaseDown>("not-tagged"));

        var (status, _) = await GetAsync(host, ModeratoHealth.ReadyPath);

        Assert.Equal(200, status);
    }

    [Fact]
    public async Task Probes_are_not_rate_limited()
    {
        await using var host = await TestHost.StartAsync(configure: options => options.RateLimiting.PermitLimit = 1);

        var statuses = new List<int>();
        for (var call = 0; call < 5; call++)
            statuses.Add((await GetAsync(host, ModeratoHealth.LivePath)).Status);

        Assert.All(statuses, status => Assert.Equal(200, status));
    }
}

public sealed class DatabaseDown : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken) =>
        Task.FromResult(
            HealthCheckResult.Unhealthy(
                "connection string Server=prod-sql;Password=hunter2 failed",
                new InvalidOperationException("secret stack")));
}
