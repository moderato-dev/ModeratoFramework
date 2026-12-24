using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moderato.Files;
using Moderato.Files.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// Brings one file of the tenant of the scope to its verdict. Fail closed: only a clean answer in time makes it usable.
internal sealed partial class TenantFileScan(
    FileRecords records,
    IFileStorage storage,
    IFileScanner scanner,
    FilesMetrics metrics,
    TimeProvider time,
    ILogger logger
)
{
    public static readonly TimeSpan ClaimMargin = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan ShortestPause = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LongestPause = TimeSpan.FromMinutes(1);

    // A third of the deadline: a scanner that hangs gets another chance.
    public static TimeSpan AttemptOf(FileRow file, DateTimeOffset now)
    {
        var attempt = (file.ScanDeadline!.Value - file.ReceivedAt!.Value) / 3;
        var left = file.ScanDeadline.Value - now;
        return left > TimeSpan.Zero && left < attempt ? left : attempt;
    }

    public async Task ScanAsync(Guid fileId, CancellationToken cancellationToken)
    {
        if (await records.Rows
            .FirstOrDefaultAsync(file => file.Id == fileId && file.NextScanAt != null, cancellationToken)
            .ConfigureAwait(false) is not { } file)
        {
            return;
        }

        if (file.State is FileState.Scanning)
            await JudgeAsync(file, cancellationToken).ConfigureAwait(false);
        if (file.State is FileState.Infected)
            await QuarantineAsync(file, cancellationToken).ConfigureAwait(false);
    }

    private async Task JudgeAsync(FileRow file, CancellationToken cancellationToken)
    {
        FileScanResult? result = time.GetUtcNow() < file.ScanDeadline
            ? await AskAsync(file, cancellationToken).ConfigureAwait(false)
            : new ScanWaiting();
        var now = time.GetUtcNow();
        switch (result)
        {
            case ScanClean clean:
                Judge(file, FileState.Clean, clean.SignatureVersion, now);
                break;
            case ScanThreat threat:
                file.Threat = Shorten(threat.Threat, FilesModelBuilderExtensions.ThreatMaxLength);
                Judge(file, FileState.Infected, threat.SignatureVersion, now);
                break;
            case null:
                LogContentChanged(logger, file.Id);
                Judge(file, FileState.ScanFailed, signatureVersion: null, now);
                break;
            case ScanFailure failure:
                LogNoVerdict(logger, file.Id, scanner.Name, failure.Reason);
                Postpone(file, now);
                break;
            case ScanWaiting:
                Postpone(file, now);
                break;
        }

        if (file.State is FileState.Infected)
            records.Audit.RecordVerdict(FileAudit.Infected, file);
        else if (file.State is FileState.ScanFailed)
            records.Audit.RecordVerdict(FileAudit.ScanFailed, file);

        await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        Alert(file);
    }

    // Null: clean, but the zone no longer holds the content that was accepted.
    [SuppressMessage("Design", "CA1031", Justification = "Whatever the scanner throws is no verdict.")]
    private async Task<FileScanResult?> AskAsync(FileRow file, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(AttemptOf(file, time.GetUtcNow()), time);
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            // WaitAsync: also for a scanner that does not look at the token.
            var result = await storage.ScanAsync(
                FileUploadOptions.ZoneContainer,
                FilePath.Parse(file.Path, null),
                file.Size,
                file.ReceivedAt!.Value,
                attempt.Token).WaitAsync(attempt.Token).ConfigureAwait(false);
            if (result is not ScanClean || await HoldsAcceptedContentAsync(file, attempt.Token).ConfigureAwait(false))
                return result;

            return null;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogAttemptFailed(logger, exception, file.Id, scanner.Name);
            return new ScanWaiting();
        }
    }

    // After the verdict: a scanner names a place, not the bytes it saw.
    private async Task<bool> HoldsAcceptedContentAsync(FileRow file, CancellationToken cancellationToken)
    {
        if (await storage.OpenReadAsync(
            FileUploadOptions.ZoneContainer,
            FilePath.Parse(file.Path, null),
            cancellationToken).ConfigureAwait(false) is not { } content)
        {
            return false;
        }

        await using var stream = content.Stream.ConfigureAwait(false);
        if (content.Length != file.Size)
            return false;

        var hashing = new HashingStream(content.Stream, file.Size);
        await using (hashing.ConfigureAwait(false))
        {
            await hashing.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);
            return hashing.Hash() == file.Hash;
        }
    }

    private void Judge(FileRow file, FileState verdict, string? signatureVersion, DateTimeOffset now)
    {
        file.State = verdict;
        file.ScannedAt = now;
        file.ScannedWith = Shorten(scanner.Name, FilesModelBuilderExtensions.ScannerMaxLength);
        file.SignatureVersion = Shorten(signatureVersion, FilesModelBuilderExtensions.ScannerMaxLength);
        // An infected file still goes to the quarantine: when that fails its claim ends and it is tried again.
        if (verdict is not FileState.Infected)
            file.NextScanAt = null;
    }

    private void Postpone(FileRow file, DateTimeOffset now)
    {
        if (now >= file.ScanDeadline)
        {
            Judge(file, FileState.ScanFailed, signatureVersion: null, now);
            return;
        }

        // Soon at first, then less and less often.
        var pause = (now - file.ReceivedAt!.Value) / 4;
        var next = now + TimeSpan.FromTicks(
            Math.Clamp(pause.Ticks, ShortestPause.Ticks, LongestPause.Ticks));
        file.NextScanAt = next < file.ScanDeadline ? next : file.ScanDeadline;
    }

    private void Alert(FileRow file)
    {
        if (file.State is FileState.Infected)
        {
            metrics.Infected(file);
            LogInfected(logger, file.Id, file.Purpose, file.Threat);
        }
        else if (file.State is FileState.ScanFailed)
        {
            metrics.ScanFailed(file);
            LogScanFailed(logger, file.Id, file.Purpose, scanner.Name);
        }
    }

    private async Task QuarantineAsync(FileRow file, CancellationToken cancellationToken)
    {
        var path = FilePath.Parse(file.Path, null);
        if (await storage.OpenReadAsync(FileUploadOptions.ZoneContainer, path, cancellationToken)
            .ConfigureAwait(false) is { } content)
        {
            await using var stream = content.Stream.ConfigureAwait(false);
            await storage.WriteAsync(FileUploadOptions.QuarantineContainer, path, content.Stream, cancellationToken)
                .ConfigureAwait(false);
            file.QuarantinedAt = time.GetUtcNow();
        }
        else
        {
            LogNoEvidence(logger, file.Id);
        }

        file.NextScanAt = null;
        await records.Db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // After the save: when this fails the cleanup removes what is left in the zone.
        await storage.DeleteAsync(FileUploadOptions.ZoneContainer, path, cancellationToken).ConfigureAwait(false);
    }

    private static string? Shorten(string? text, int maximum) => text?.Length > maximum ? text[..maximum] : text;

    [LoggerMessage(LogLevel.Warning, "The scan of file {FileId} with {Scanner} failed.")]
    private static partial void LogAttemptFailed(ILogger logger, Exception exception, Guid fileId, string scanner);

    [LoggerMessage(LogLevel.Warning, "Scanner {Scanner} has no verdict on file {FileId}: {Reason}")]
    private static partial void LogNoVerdict(ILogger logger, Guid fileId, string scanner, string reason);

    [LoggerMessage(LogLevel.Error, "The content of file {FileId} changed after it was accepted.")]
    private static partial void LogContentChanged(ILogger logger, Guid fileId);

    [LoggerMessage(LogLevel.Error, "File {FileId} ({Purpose}) holds malware ({Threat}); it goes to the quarantine.")]
    private static partial void LogInfected(ILogger logger, Guid fileId, string purpose, string? threat);

    [LoggerMessage(
        LogLevel.Error,
        "File {FileId} ({Purpose}) got no usable verdict of {Scanner}; it counts as unsafe.")]
    private static partial void LogScanFailed(ILogger logger, Guid fileId, string purpose, string scanner);

    [LoggerMessage(LogLevel.Warning, "Infected file {FileId} has no content any more: nothing to keep as evidence.")]
    private static partial void LogNoEvidence(ILogger logger, Guid fileId);
}
