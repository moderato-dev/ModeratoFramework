using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Files.EntityFrameworkCore;
using Moderato.Jobs.Abstractions;

namespace Moderato.Modules.Files.Application;

internal sealed record CleanUpFilesArgs;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class CleanUpFilesJob(
    [FromKeyedServices(FilesModule.ModuleName)] IFileCleanup cleanup
) : IJob<CleanUpFilesArgs>
{
    public static string Name => "files.clean-up";

    public async Task<JobOutcome> ExecuteAsync(
        CleanUpFilesArgs args,
        JobContext context,
        CancellationToken cancellationToken)
    {
        await cleanup.CleanUpAsync(cancellationToken).ConfigureAwait(false);
        return JobOutcome.Succeeded;
    }
}
