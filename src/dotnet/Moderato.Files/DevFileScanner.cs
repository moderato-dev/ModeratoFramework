using System.Text;
using Moderato.Files.Abstractions;

namespace Moderato.Files;

// Finds the EICAR test text anywhere in the content, so a test file can also start as a PDF.
internal sealed class DevFileScanner(
    TimeSpan duration,
    TimeProvider time
) : IFileScanner
{
    // In two parts: a virus scanner on a developer machine would remove this assembly.
    private static readonly byte[] Eicar = Encoding.ASCII.GetBytes(
        string.Concat(@"X5O!P%@AP[4\PZX54(P^)7CC)7}$EICAR-STANDARD-", "ANTIVIRUS-TEST-FILE!$H+H*"));

    public string Name => "dev";

    public async Task<FileScanResult> ScanAsync(ScannedFile file, CancellationToken cancellationToken)
    {
        if (time.GetUtcNow() < file.ReceivedAt + duration)
            return new ScanWaiting();

        if (await file.OpenReadAsync(cancellationToken).ConfigureAwait(false) is not { } content)
            return new ScanFailure("The file has no content.");

        return await HasEicarAsync(content, cancellationToken).ConfigureAwait(false)
            ? new ScanThreat("EICAR-Test-File", "dev")
            : new ScanClean("dev");
    }

    private static async Task<bool> HasEicarAsync(FileContent content, CancellationToken cancellationToken)
    {
        await using var stream = content.Stream.ConfigureAwait(false);
        var buffer = new byte[81920];
        var kept = 0;
        int read;
        while ((read = await content.Stream.ReadAsync(buffer.AsMemory(kept), cancellationToken)
            .ConfigureAwait(false)) > 0)
        {
            var filled = kept + read;
            if (buffer.AsSpan(0, filled).IndexOf(Eicar) >= 0)
                return true;

            // The text can lie across two reads.
            kept = Math.Min(filled, Eicar.Length - 1);
            buffer.AsSpan(filled - kept, kept).CopyTo(buffer);
        }

        return false;
    }
}
