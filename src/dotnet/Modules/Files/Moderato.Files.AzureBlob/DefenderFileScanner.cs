namespace Moderato.Files.AzureBlob;

// Defender scans a blob when it is written and leaves its answer in the index tags. The upload link cannot set tags.
internal sealed class DefenderFileScanner(
    AzureBlobAccounts accounts
) : IFileScanner
{
    // Azure writes "Malware Scanning", its documentation "Malware scanning".
    private const string ResultTag = "Malware Scanning scan result";

    public string Name => "defender-for-storage";

    public async Task<FileScanResult> ScanAsync(ScannedFile file, CancellationToken cancellationToken)
    {
        var tags = await TagsOfAsync(file.Blob, cancellationToken).ConfigureAwait(false);
        var result = tags.FirstOrDefault(tag => string.Equals(tag.Key, ResultTag, StringComparison.OrdinalIgnoreCase))
            .Value;

        // Everything else (Error, Not scanned, a value of tomorrow) is no verdict.
        return result switch
        {
            null => new ScanWaiting(),
            "No threats found" => new ScanClean(),
            "Malicious" => new ScanThreat(),
            _ => new ScanFailure($"Defender for Storage answers '{result}'."),
        };
    }

    private async Task<IDictionary<string, string>> TagsOfAsync(
        BlobLocation blob,
        CancellationToken cancellationToken)
    {
        var client = accounts.ClientOf(blob.Container.Account)
            .GetBlobContainerClient(blob.Container.Name)
            .GetBlobClient(blob.Key);
        var tags = await client.GetTagsAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        return tags.Value.Tags;
    }
}
