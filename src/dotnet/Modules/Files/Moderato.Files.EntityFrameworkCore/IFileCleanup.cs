namespace Moderato.Files.EntityFrameworkCore;

/// <summary>Removes leftovers of the host and of every tenant: files no action picked up, evidence of
/// infected files after its retention, content without a record and
/// records without content. Call it from a daily recurring job (<c>RecurringScope.Host</c>) of the module that keeps
/// the records, resolved keyed by that module's name.</summary>
public interface IFileCleanup
{
    /// <summary>Cleans up once. Safe to repeat and to run next to uploads.</summary>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<FileCleanupResult> CleanUpAsync(CancellationToken cancellationToken);
}

/// <summary>What a cleanup removed.</summary>
/// <param name="NotPickedUp">Files no action picked up in time.</param>
/// <param name="ContentWithoutRecord">Stored content without a record.</param>
/// <param name="RecordsWithoutContent">Records without content.</param>
/// <param name="Evidence">Infected files whose retention is over.</param>
public sealed record FileCleanupResult(
    int NotPickedUp,
    int ContentWithoutRecord,
    int RecordsWithoutContent,
    int Evidence
);
