using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Migrations;
using Moderato.Modules.Settings.Infrastructure.Database;
using Moderato.Settings.Abstractions;
using Moderato.Modularity;
using Moderato.Modules.Settings.Infrastructure;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Settings.Tests;

public sealed class AddingTheSettingsModule
{
    private const string UnreachableDatabase =
        "Server=tcp:127.0.0.1,1;Database=none;Connect Timeout=1;Encrypt=false;User ID=x;Password=x";

    private const string ConnectionString = "Server=unused;Database=unused;Integrated Security=true";

    [Fact]
    public void Installs_a_module_named_settings()
    {
        var builder = Builder();

        builder.AddSettingsModule(settings => settings.UseSqlServer(ConnectionString));

        Assert.Equal("settings", Assert.Single(builder.GetModuleRegistry().Modules).Name);
    }

    [Fact]
    public void Every_string_column_has_a_length_or_an_explicit_column_type()
    {
        var builder = Builder();
        builder.AddSettingsModule(settings => settings.UseSqlServer(ConnectionString));

        using var services = builder.Services.BuildServiceProvider();

        SchemaAssert.EveryStringColumnHasALength<SettingsDbContext>(services);
    }

    [Fact]
    public void Needs_a_database()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Builder().AddSettingsModule(_ => { }));

        Assert.Contains("UseSqlServer", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Added_without_its_settings_it_names_the_way_to_add_it()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Builder().AddModule<SettingsModule>());

        Assert.Contains("AddSettingsModule", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_its_database_the_host_does_not_start_unless_loading_is_off()
    {
        await Assert.ThrowsAsync<SqlException>(() => StartAsync(isRefreshEnabled: true, hasJobs: true));
        await StartAsync(isRefreshEnabled: false);
    }

    [Fact]
    public async Task Without_a_jobs_runtime_the_host_does_not_start()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(isRefreshEnabled: true));

        Assert.Contains("AddModeratoJobs", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refresh_that_fails_after_its_retries_keeps_the_values_in_use()
    {
        var builder = Builder();
        builder.AddSettingsModule(settings => settings.UseSqlServer(
            UnreachableDatabase,
            // 0: a refused connection on Linux, which is not on the list of transient errors.
            sql => sql.EnableRetryOnFailure(1, TimeSpan.Zero, errorNumbersToAdd: [0])));
        await using var services = builder.Services.BuildServiceProvider();
        var values = services.GetRequiredService<SettingValues>();
        await Assert.ThrowsAsync<RetryLimitExceededException>(
            () => values.RefreshAsync(TestContext.Current.CancellationToken));

        await values.TryRefreshAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Migrates_and_corrects_in_the_Settings_database() =>
        Assert.Equal(
            ["Settings", "Settings"],
            new MigratorBuilder().AddSettings()
                .CorrectSettings("fewer", "Shop:Orders:MaxTickets", SettingLimit.AtMost(6), SettingCorrection.Nearest)
                .Steps.Select(step => step.ConnectionStringName));

    private static async Task StartAsync(bool isRefreshEnabled, bool hasJobs = false)
    {
        var builder = Builder();
        if (hasJobs)
            builder.AddModeratoJobs(jobs => jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = false));

        builder.Configuration["Moderato:Settings:Refresh:IsEnabled"] = isRefreshEnabled.ToString();
        builder.AddSettingsModule(settings => settings.UseSqlServer(UnreachableDatabase));
        using var host = builder.Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private static HostApplicationBuilder Builder() =>
        Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
}
