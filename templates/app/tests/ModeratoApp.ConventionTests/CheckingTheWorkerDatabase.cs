using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moderato.ServiceDefaults;
using ModeratoApp.Worker;

namespace ModeratoApp.ConventionTests;

public sealed class CheckingTheWorkerDatabase
{
    private const string Section = "ConnectionStrings";

    [Fact]
    public async Task The_worker_is_not_ready_when_the_database_does_not_answer()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ConfigurationPath.Combine(Section, "Default")] = "Server=127.0.0.1,1;Database=none;Connect Timeout=2;Encrypt=false",
        }).Build();

        var result = await new WorkerDatabaseCheck(configuration).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task The_worker_registers_the_database_check_as_a_ready_check()
    {
        using var host = ModeratoApp.Worker.Program.CreateBuilder([
            $"--{ConfigurationPath.Combine(WorkerOptions.Section, nameof(WorkerOptions.HealthPort))}=0",
            $"--{ConfigurationPath.Combine(Section, "Default")}=Server=127.0.0.1,1;Database=none;Connect Timeout=2;Encrypt=false",
        ]).Build();

        var report = await host.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(registration => registration.Tags.Contains(ModeratoHealth.ReadyTag));

        Assert.Equal(HealthStatus.Unhealthy, report.Status);
    }
}
