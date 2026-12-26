using Moderato.Files.Abstractions;

namespace Moderato.Files;

/// <summary>The scanner port: judges one file. An adapter that reads the bytes answers at once (a virus scanner in a
/// container); one whose storage scans by itself looks up the verdict and answers <see cref="ScanWaiting"/> until it is
/// there. The host chooses one, as singleton: <see cref="ModeratoFilesBuilder.UseScanner"/>.</summary>
public interface IFileScanner
{
    /// <summary>The name in the file record and the audit trail (<c>clamav</c>), at most 100 characters.</summary>
    string Name { get; }

    /// <summary>Judges a file. Called again later after <see cref="ScanWaiting"/>, <see cref="ScanFailure"/> or an
    /// exception, until the deadline of the upload; without a verdict by then the file counts as unsafe.</summary>
    /// <param name="file">The file.</param>
    /// <param name="cancellationToken">Cancels this attempt.</param>
    Task<FileScanResult> ScanAsync(ScannedFile file, CancellationToken cancellationToken);
}

/// <summary>What a scanner says. Only <see cref="ScanClean"/> makes a file usable: answer it only for a real
/// verdict.</summary>
public union FileScanResult(ScanClean, ScanThreat, ScanWaiting, ScanFailure);

/// <summary>No malware found.</summary>
/// <param name="SignatureVersion">The version of the malware signatures, when the scanner tells it.</param>
public sealed record ScanClean(string? SignatureVersion = null);

/// <summary>The file holds malware.</summary>
/// <param name="Threat">The name of the malware, when the scanner tells it.</param>
/// <param name="SignatureVersion">The version of the malware signatures, when the scanner tells it.</param>
public sealed record ScanThreat(string? Threat = null, string? SignatureVersion = null);

/// <summary>The scan is still running.</summary>
public sealed record ScanWaiting;

/// <summary>The scanner could not judge the file this time.</summary>
/// <param name="Reason">Why, for the log.</param>
public sealed record ScanFailure(string Reason);

/// <summary>A file to scan.</summary>
/// <param name="store">The storage that holds it.</param>
/// <param name="blob">Where it lies, for a scanner that belongs to the storage.</param>
/// <param name="size">The size in bytes.</param>
/// <param name="receivedAt">When its content arrived.</param>
public sealed class ScannedFile(
    IBlobStore store,
    BlobLocation blob,
    long size,
    DateTimeOffset receivedAt
)
{
    /// <summary>Where it lies.</summary>
    public BlobLocation Blob { get; } = blob;

    /// <summary>The size in bytes.</summary>
    public long Size { get; } = size;

    /// <summary>When its content arrived.</summary>
    public DateTimeOffset ReceivedAt { get; } = receivedAt;

    /// <summary>Opens the content; the caller disposes the stream.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The content, or <see langword="null"/> when it is gone.</returns>
    public Task<FileContent?> OpenReadAsync(CancellationToken cancellationToken) =>
        store.OpenReadAsync(Blob, cancellationToken);
}
