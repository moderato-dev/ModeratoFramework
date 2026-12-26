namespace Moderato.Files;

internal sealed class NoFileScanner : IFileScanner
{
    public string Name => "none";

    public Task<FileScanResult> ScanAsync(ScannedFile file, CancellationToken cancellationToken) =>
        Task.FromResult<FileScanResult>(new ScanClean());
}
