using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Files;
using Moderato.Files.EntityFrameworkCore;
using Moderato.Files.FileSystem;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Files.Infrastructure.Database;
using Moderato.Modules.Files.Migrations;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Files.Tests;

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class FilesDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        FilesMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RunningTheFilesModule(
    FilesDatabase database
) : IClassFixture<FilesDatabase>,
    IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("moderato-files-");

    [Fact]
    public async Task It_starts_on_its_migrated_schema_and_cleans_up()
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = database.Database.ConnectionString,
            ["Moderato:Files:ContainerCreation"] = "Create",
            ["Moderato:Files:Containers:uploads:Delivery"] = "Stream",
            ["Moderato:Files:Containers:quarantine:Delivery"] = "Stream",
            ["Moderato:Files:FileSystem:RootPath"] = _root.FullName,
            ["Moderato:Files:Uploads:MaxSize"] = "1000",
            ["Moderato:Files:Uploads:AllowedExtensions:0"] = "pdf",
        });
        builder.AddModeratoFiles(files => files.UseFileSystem().UseNoScanner());
        builder.AddFilesModule(files => files
            .UsedBy("events")
            .UseSqlServerConnectionString("Files", fallbackName: "Default"));
        builder.Services.AddModeratoMessaging(
            m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        builder.Services.AddModeratoJobs(jobs => jobs.UseInMemory());
        using var host = builder.Build();

        await host.StartAsync(TestContext.Current.CancellationToken);

        await using var scope = host.Services.CreateAsyncScope();
        await SchemaAssert.MatchesModelAsync(scope.ServiceProvider.GetRequiredService<FilesDbContext>());
        var cleaned = await scope.ServiceProvider.GetRequiredKeyedService<IFileCleanup>(FilesModule.ModuleName)
            .CleanUpAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new FileCleanupResult(0, 0, 0, 0), cleaned);
        Assert.Equal(["files.clean-up"], host.Services.GetRequiredService<IJobRegistry>().JobNames);
    }

    public void Dispose() => _root.Delete(recursive: true);
}
