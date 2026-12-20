using Moderato.Migrations;

namespace ModeratoApp.Migrator;

// Namespaced: the tests reference this project next to the host and its global Program.
internal static class Program
{
    public static Task<int> Main(string[] args) => ModeratoMigrator.RunAsync(args, DatabaseMigrations.Configure);
}
