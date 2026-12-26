using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moderato.ServiceDefaults;
using ModeratoApp.Worker;

namespace ModeratoApp.ConventionTests;

public sealed class ProbingTheWorkerHealth
{
    [Fact]
    public async Task The_worker_is_live_while_the_process_runs()
    {
        var response = await Ask(HealthStatus.Unhealthy, ModeratoHealth.LivePath);

        Assert.StartsWith("HTTP/1.1 200", response, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HealthStatus.Healthy, "200")]
    [InlineData(HealthStatus.Degraded, "200")]
    [InlineData(HealthStatus.Unhealthy, "503")]
    public async Task The_worker_is_ready_when_its_ready_checks_pass(HealthStatus check, string code)
    {
        var response = await Ask(check, ModeratoHealth.ReadyPath);

        Assert.StartsWith($"HTTP/1.1 {code}", response, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_worker_answers_other_paths_with_not_found()
    {
        var response = await Ask(HealthStatus.Healthy, "/other");

        Assert.StartsWith("HTTP/1.1 404", response, StringComparison.Ordinal);
    }

    private static async Task<string> Ask(HealthStatus readyCheck, string path)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddHealthChecks().AddCheck(
            "dependency",
            () => new HealthCheckResult(readyCheck),
            tags: [ModeratoHealth.ReadyTag]);
        using var provider = services.BuildServiceProvider();
        using var probe = new WorkerHealthProbe(provider.GetRequiredService<HealthCheckService>(), 0);
        await probe.StartAsync(CancellationToken.None);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", probe.Port);
            var stream = client.GetStream();
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: worker\r\n\r\n"));
            using var reader = new StreamReader(stream, Encoding.ASCII);
            return await reader.ReadToEndAsync();
        }
        finally
        {
            await probe.StopAsync(CancellationToken.None);
        }
    }
}
