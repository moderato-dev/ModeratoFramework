using Microsoft.Extensions.Hosting;

namespace ModeratoApp.Migrator;

/// <summary>
/// The deploy step before the new version starts (ADR-0005): any runner that starts a process or a container runs it, with an
/// identity that may run DDL. Exit code 0: every database is up to date; an exception fails the step. A namespaced entry point:
/// the tests reference this project next to the host and its global <c>Program</c>.
/// </summary>
internal static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        await DatabaseMigrations.RunAsync(builder.Configuration, CancellationToken.None, isCreatingMissingDatabases: builder.Environment.IsDevelopment());
    }
}
