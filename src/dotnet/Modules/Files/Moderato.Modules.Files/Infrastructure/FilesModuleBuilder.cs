using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Files.Infrastructure;

/// <summary>The host's settings of the files module: which modules keep their files in it, and its database.</summary>
public sealed class FilesModuleBuilder
{
    private readonly List<string> _modules = [];

    internal FilesModuleBuilder()
    {
    }

    internal IReadOnlyList<string> Modules => _modules;

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>Lists the modules that keep their files here, explicitly.</summary>
    /// <param name="modules">Their names; each also says <c>files.StoredIn("files")</c>.</param>
    public FilesModuleBuilder UsedBy(params IEnumerable<string> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _modules.AddRange(modules);
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read when the
    /// first <c>DbContext</c> is built.</summary>
    /// <param name="name">The name.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    /// <param name="fallbackName">The name to use when the first is missing: often the application's database.</param>
    public FilesModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString(name)
                ?? (fallbackName is null ? null : configuration.GetConnectionString(fallbackName))
                ?? throw new InvalidOperationException(
                    $"The files module's connection string '{name}'"
                    + $"{(fallbackName is null ? "" : $" (or '{fallbackName}')")} is missing.");
            options.UseSqlServer(connectionString, sqlServer);
        };
        return this;
    }

    internal void Validate()
    {
        if (_modules.Count == 0)
            throw new InvalidOperationException("The files module has no users: add files.UsedBy(\"<module>\").");

        if (Database is null)
        {
            throw new InvalidOperationException(
                "The files module has no database: add files.UseSqlServerConnectionString(name).");
        }
    }
}
