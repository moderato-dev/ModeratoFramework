using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>Choosing Hangfire as the job adapter of a host.</summary>
public sealed class UsingHangfire
{
    private const string ConnectionString = "Server=localhost,1433;Database=jobs;User "
        + "ID=sa;Password=unused;TrustServerCertificate=True";

    [Fact]
    public void Registers_Hangfire_as_the_backend_of_the_job_runtime()
    {
        using var provider = Build(j => j.UseHangfire("Jobs"));

        Assert.IsType<HangfireJobBackend>(provider.GetRequiredService<IJobBackend>());
        Assert.Same(provider.GetRequiredService<IJobBackend>(), provider.GetRequiredService<IRecurringJobBackend>());
    }

    [Fact]
    public void Reads_the_connection_string_by_name_from_configuration()
    {
        using var provider = Build(j => j.UseHangfire("Jobs", o => o.SchemaName = "jobs_hf"));

        var storage = provider.GetRequiredService<HangfireJobsStorage>();

        Assert.Equal(("jobs_hf", ConnectionString), (storage.SchemaName, storage.ConnectionString));
    }

    [Fact]
    public void Names_the_connection_string_that_is_missing()
    {
        using var provider = Build(j => j.UseHangfire("Scheduler"));

        var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IJobBackend>());

        Assert.Contains("ConnectionStrings:Scheduler", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Reads_the_fallback_when_the_connection_string_is_missing()
    {
        using var provider = Build(j => j.UseHangfire("Scheduler", fallbackName: "Jobs"));

        Assert.Equal(ConnectionString, provider.GetRequiredService<HangfireJobsStorage>().ConnectionString);
    }

    [Fact]
    public void Prefers_its_own_connection_string_over_the_fallback()
    {
        using var provider = Build(j => j.UseHangfire("Jobs", fallbackName: "Default"), ("Default", "Server=other"));

        Assert.Equal(ConnectionString, provider.GetRequiredService<HangfireJobsStorage>().ConnectionString);
    }

    // As the Migrator: a blank value is a mistake, not a missing one. Falling back would run on another database.
    [Fact]
    public void A_blank_connection_string_does_not_fall_back()
    {
        using var provider = Build(j => j.UseHangfire("Scheduler", fallbackName: "Jobs"), ("Scheduler", ""));

        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IJobBackend>());
    }

    [Fact]
    public void Names_both_connection_strings_when_the_fallback_is_missing_too()
    {
        using var provider = Build(j => j.UseHangfire("Scheduler", fallbackName: "Default"));

        var exception = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IJobBackend>());

        Assert.Contains(
            "'ConnectionStrings:Scheduler' (or 'ConnectionStrings:Default')",
            exception.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Runs_a_Hangfire_server_in_the_host()
    {
        using var provider = Build(j => j.UseHangfire("Jobs"));

        Assert.Contains(provider.GetServices<IHostedService>(), service => service is HangfireJobsServer);
    }

    [Fact]
    public void Only_stores_jobs_when_the_server_is_disabled()
    {
        using var provider = Build(j => j.UseHangfire("Jobs", o => o.IsServerEnabled = false));

        Assert.DoesNotContain(provider.GetServices<IHostedService>(), service => service is HangfireJobsServer);
    }

    [Fact]
    public void Checks_the_schema_at_start_before_the_server_starts()
    {
        using var provider = Build(j => j.UseHangfire("Jobs"));

        var hosted = provider.GetServices<IHostedService>().ToList();

        Assert.True(
            hosted.FindIndex(s => s is HangfireSchemaInitializer) < hosted.FindIndex(s => s is HangfireJobsServer));
    }

    [Fact]
    public void Refuses_a_blank_connection_string_name()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() => services.AddModeratoJobs(j => j.UseHangfire(" ")));
    }

    private static ServiceProvider Build(
        Action<ModeratoJobsBuilder> configure,
        params (string Name, string Value)[] more)
    {
        var settings = new Dictionary<string, string?> { ["ConnectionStrings:Jobs"] = ConnectionString };
        foreach (var (name, value) in more)
            settings[$"ConnectionStrings:{name}"] = value;
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddLogging();
        services.AddModeratoJobs(configure);
        return services.BuildServiceProvider();
    }
}
