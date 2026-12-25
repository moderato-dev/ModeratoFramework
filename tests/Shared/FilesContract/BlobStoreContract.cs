using System.Security.Cryptography;
using System.Text;

namespace Moderato.Files.Contract;

public abstract class BlobStoreContract
{
    // Above the 5 MB part size of S3, so the multipart path runs too.
    private const int LargeSize = 6 * 1024 * 1024;

    private readonly BlobContainer _container = new(null, $"contract-{Guid.NewGuid():N}");

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected abstract IBlobStore Store { get; }

    [Fact]
    public async Task Reading_gives_the_bytes_and_length_that_were_written()
    {
        var blob = await NewBlobAsync();

        await Store.WriteAsync(blob, Bytes("floorplan"), Cancellation);

        Assert.Equal("floorplan", await ReadAsync(blob));
    }

    [Fact]
    public async Task Writing_again_replaces_the_file()
    {
        var blob = await NewBlobAsync();
        await Store.WriteAsync(blob, Bytes("a long first version"), Cancellation);

        await Store.WriteAsync(blob, Bytes("second"), Cancellation);

        Assert.Equal("second", await ReadAsync(blob));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(LargeSize)]
    public async Task Creating_a_file_that_exists_keeps_the_first_one(int size)
    {
        var blob = await NewBlobAsync();

        var created = await Store.TryCreateAsync(blob, Bytes("first"), Cancellation);
        var createdAgain = await Store.TryCreateAsync(blob, new UploadStream(new byte[size]), Cancellation);

        Assert.Equal((true, false), (created, createdAgain));
        Assert.Equal("first", await ReadAsync(blob));
    }

    [Fact]
    public async Task Of_two_creations_at_once_one_wins()
    {
        var blob = await NewBlobAsync();

        var created = await Task.WhenAll(
            Store.TryCreateAsync(blob, Bytes("one"), Cancellation),
            Store.TryCreateAsync(blob, Bytes("two"), Cancellation));

        Assert.Single(created, isCreated => isCreated);
        Assert.Equal(created[0] ? "one" : "two", await ReadAsync(blob));
    }

    [Fact]
    public async Task A_large_upload_of_unknown_length_arrives_whole()
    {
        var blob = await NewBlobAsync();
        var bytes = RandomNumberGenerator.GetBytes(LargeSize);

        await Store.WriteAsync(blob, new UploadStream(bytes), Cancellation);

        var content = await Store.OpenReadAsync(blob, Cancellation);
        Assert.NotNull(content);
        await using var stream = content.Stream;
        using var read = new MemoryStream();
        await stream.CopyToAsync(read, Cancellation);
        Assert.Equal(LargeSize, content.Length);
        Assert.True(bytes.AsSpan().SequenceEqual(read.ToArray()));
    }

    [Fact]
    public async Task An_upload_that_breaks_off_leaves_the_previous_file()
    {
        var blob = await NewBlobAsync();
        await Store.WriteAsync(blob, Bytes("previous"), Cancellation);

        await Assert.ThrowsAnyAsync<Exception>(
            () => Store.WriteAsync(blob, new UploadStream(new byte[LargeSize], failsAt: LargeSize - 1), Cancellation));

        Assert.Equal("previous", await ReadAsync(blob));
    }

    [Fact]
    public async Task A_file_that_was_never_written_is_not_found()
    {
        var blob = await NewBlobAsync();

        Assert.Null(await Store.OpenReadAsync(blob, Cancellation));
    }

    [Fact]
    public async Task A_deleted_file_is_gone_and_deleting_it_again_is_no_error()
    {
        var blob = await NewBlobAsync();
        await Store.WriteAsync(blob, Bytes("floorplan"), Cancellation);

        await Store.DeleteAsync(blob, Cancellation);
        await Store.DeleteAsync(blob, Cancellation);

        Assert.Null(await Store.OpenReadAsync(blob, Cancellation));
    }

    [Fact]
    public async Task A_missing_container_is_an_error_not_a_missing_file()
    {
        var blob = new BlobLocation(_container, "floorplans/1");

        Assert.False(await Store.ContainerExistsAsync(_container, Cancellation));
        await Assert.ThrowsAnyAsync<Exception>(() => Store.WriteAsync(blob, Bytes("lost"), Cancellation));
        await Assert.ThrowsAnyAsync<Exception>(() => Store.OpenReadAsync(blob, Cancellation));
        Assert.False(await Store.ContainerExistsAsync(_container, Cancellation));
    }

    [Fact]
    public async Task Creating_a_container_that_exists_keeps_its_files()
    {
        var blob = await NewBlobAsync();
        await Store.WriteAsync(blob, Bytes("floorplan"), Cancellation);

        await Store.CreateContainerAsync(_container, Cancellation);

        Assert.True(await Store.ContainerExistsAsync(_container, Cancellation));
        Assert.Equal("floorplan", await ReadAsync(blob));
    }

    [Fact]
    public async Task A_list_gives_the_files_under_a_prefix_and_nothing_else()
    {
        var first = await NewBlobAsync();
        var folder = first.Key[..(first.Key.LastIndexOf('/', StringComparison.Ordinal) + 1)];
        var second = first with { Key = $"{folder}{Guid.NewGuid()}" };
        var elsewhere = first with { Key = $"other/{Guid.NewGuid()}" };
        foreach (var blob in new[] { first, second, elsewhere })
            await Store.WriteAsync(blob, Bytes("floorplan"), Cancellation);

        var listed = await Store.ListAsync(_container, folder, Cancellation).ToListAsync(Cancellation);

        Assert.Equal(new[] { first.Key, second.Key }.Order(), listed.Select(blob => blob.Key).Order());
        Assert.All(listed, blob => Assert.InRange(blob.LastModified.Year, 2026, 2100));
        Assert.Empty(await Store.ListAsync(_container, "nothing/", Cancellation).ToListAsync(Cancellation));
    }

    protected static MemoryStream Bytes(string text) => new(Encoding.UTF8.GetBytes(text));

    protected async Task<BlobLocation> NewBlobAsync()
    {
        await Store.CreateContainerAsync(_container, Cancellation);
        return new BlobLocation(_container, $"{Guid.NewGuid()}/floorplans/{Guid.NewGuid()}");
    }

    private async Task<string> ReadAsync(BlobLocation blob)
    {
        var content = await Store.OpenReadAsync(blob, Cancellation);
        Assert.NotNull(content);
        using var reader = new StreamReader(content.Stream);
        var text = await reader.ReadToEndAsync(Cancellation);
        Assert.Equal(text.Length, content.Length);
        return text;
    }
}
