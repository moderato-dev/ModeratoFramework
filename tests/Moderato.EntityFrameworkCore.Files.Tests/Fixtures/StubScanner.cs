using Moderato.Files;

namespace Moderato.EntityFrameworkCore.Files.Tests.Fixtures;

internal sealed class StubScanner : IFileScanner
{
    public string Name => "stub";

    public Func<ScannedFile, CancellationToken, Task<FileScanResult>> Scan { get; set; } =
        (_, _) => Task.FromResult<FileScanResult>(new ScanClean("v1"));

    public int Attempts { get; private set; }

    public void Answer(FileScanResult result) => Scan = (_, _) => Task.FromResult(result);

    public Task<FileScanResult> ScanAsync(ScannedFile file, CancellationToken cancellationToken)
    {
        Attempts++;
        return Scan(file, cancellationToken);
    }
}
