using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Files.EntityFrameworkCore;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Files.Application;
using Moderato.Modules.Files.Infrastructure;
using Moderato.Modules.Files.Infrastructure.Database;

namespace Moderato.Modules.Files;

/// <summary>The central files module (ADR-0059): keeps the file records of the modules that say
/// <c>files.StoredIn(FilesModule.ModuleName)</c> and cleans up leftovers every night. Added by the host with
/// <see cref="FilesModuleHostApplicationBuilderExtensions.AddFilesModule"/>.</summary>
public sealed class FilesModule : IFrameworkModule
{
    /// <summary>The module name and its schema.</summary>
    public const string ModuleName = "files";

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;FilesModule&gt;()</c> instead of
    /// <c>AddFilesModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(FilesModuleBuilder))?.ImplementationInstance as FilesModuleBuilder
            ?? throw new InvalidOperationException(
                "The files module needs its modules and database: add it with builder.AddFilesModule(files => "
                + "files.UsedBy(...).UseSqlServerConnectionString(...)).");

        services.AddDbContext<FilesDbContext>(settings.Database!);
        services.AddMessaging(ModuleName, m => m
            .UseEntityFrameworkOutbox<FilesDbContext>()
            .UseEntityFrameworkAuditing<FilesDbContext>(_ => { })
            .HostEntityFrameworkFiles<FilesDbContext>(settings.Modules));
        services.AddJobs(ModuleName, jobs => jobs
            .AddJob<CleanUpFilesJob>()
            .AddRecurring(
                CleanUpFilesJob.Name,
                new CleanUpFilesArgs(),
                JobSchedule.Cron("23 2 * * *"),
                "Etc/UTC",
                RecurringScope.Host));
    }
}
