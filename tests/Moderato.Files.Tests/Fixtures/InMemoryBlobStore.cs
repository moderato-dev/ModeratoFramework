namespace Moderato.Files.Tests.Fixtures;

internal sealed class InMemoryBlobStore : IBlobStore
{
    public Dictionary<BlobLocation, byte[]> Blobs { get; } = [];

    public HashSet<BlobContainer> Containers { get; } = [];

    public DownloadLink? LastLink { get; private set; }

    public bool CanCreateDownloadLinks { get; init; } = true;

    public async Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken)
    {
        using var bytes = new MemoryStream();
        await content.CopyToAsync(bytes, cancellationToken);
        Blobs[blob] = bytes.ToArray();
    }

    public Task<FileContent?> OpenReadAsync(BlobLocation blob, CancellationToken cancellationToken) =>
        Task.FromResult(
            Blobs.TryGetValue(blob, out var bytes) ? new FileContent(new MemoryStream(bytes), bytes.Length) : null);

    public Task<Uri> CreateDownloadLinkAsync(
        BlobLocation blob,
        DownloadLink link,
        CancellationToken cancellationToken)
    {
        LastLink = link;
        return Task.FromResult(new Uri($"https://storage.example/{blob.Container.Name}/{blob.Key}?signed"));
    }

    public Task DeleteAsync(BlobLocation blob, CancellationToken cancellationToken)
    {
        Blobs.Remove(blob);
        return Task.CompletedTask;
    }

    public Task<bool> ContainerExistsAsync(BlobContainer container, CancellationToken cancellationToken) =>
        Task.FromResult(Containers.Contains(container));

    public Task CreateContainerAsync(BlobContainer container, CancellationToken cancellationToken)
    {
        Containers.Add(container);
        return Task.CompletedTask;
    }
}
