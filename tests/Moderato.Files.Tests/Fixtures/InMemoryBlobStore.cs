using Microsoft.Extensions.Time.Testing;
using Moderato.Files.Abstractions;

namespace Moderato.Files.Tests.Fixtures;

internal sealed class InMemoryBlobStore : IBlobStore
{
    public Dictionary<BlobLocation, byte[]> Blobs { get; } = [];

    public Dictionary<BlobLocation, DateTimeOffset> WrittenAt { get; } = [];

    public TimeProvider Time { get; init; } = new FakeTimeProvider();

    public HashSet<BlobContainer> Containers { get; } = [];

    public DownloadLink? LastLink { get; private set; }

    public bool IsReadOnly { get; set; }

    public bool CanCreateLinks { get; init; } = true;

    public async Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken)
    {
        if (IsReadOnly)
            throw new IOException("The storage is read only.");

        using var bytes = new MemoryStream();
        await content.CopyToAsync(bytes, cancellationToken);
        Blobs[blob] = bytes.ToArray();
        WrittenAt[blob] = Time.GetUtcNow();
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

    public Task<SignedUpload> CreateUploadLinkAsync(
        BlobLocation blob,
        UploadLink link,
        CancellationToken cancellationToken) =>
        Task.FromResult(new SignedUpload(
            new Uri($"https://storage.example/{blob.Container.Name}/{blob.Key}?upload"),
            new Dictionary<string, string>()));

    public IAsyncEnumerable<StoredBlob> ListAsync(
        BlobContainer container,
        string prefix,
        CancellationToken cancellationToken) =>
        Blobs.Keys
            .Where(blob => blob.Container == container && blob.Key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(blob => new StoredBlob(blob.Key, WrittenAt.GetValueOrDefault(blob)))
            .ToList()
            .ToAsyncEnumerable();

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
