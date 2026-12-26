using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ModeratoApp.Worker;

namespace ModeratoApp.ConventionTests;

public sealed class CheckingTheWorkerDatabase
{
    [Fact]
    public async Task The_worker_is_not_ready_when_the_database_does_not_answer()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = "Server=127.0.0.1,1;Database=none;Connect Timeout=2;Encrypt=false",
        }).Build();

        var result = await new WorkerDatabaseCheck(configuration).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }
}
