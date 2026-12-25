using System.Security.Cryptography;
using Moderato.Files.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// Hashes and counts what is read, and stops an upload that is longer than it said.
internal sealed class HashingStream(
    Stream inner,
    long maximum
) : Stream
{
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

    private readonly byte[] _start = new byte[FileType.StartLength];

    public ReadOnlySpan<byte> Start => _start.AsSpan(0, (int)Math.Min(Count, _start.Length));

    public long Count { get; private set; }

    public bool IsTooLong => Count > maximum;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public string Hash() => Convert.ToHexStringLower(_hash.GetCurrentHash());

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = inner.Read(buffer);
        Add(buffer[..read]);
        return read;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        Add(buffer.Span[..read]);
        return read;
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _hash.Dispose();
        base.Dispose(disposing);
    }

    private void Add(ReadOnlySpan<byte> bytes)
    {
        _hash.AppendData(bytes);
        if (Count < _start.Length)
        {
            var missing = _start.AsSpan((int)Count);
            bytes[..Math.Min(bytes.Length, missing.Length)].CopyTo(missing);
        }

        Count += bytes.Length;
        if (IsTooLong)
            throw new IOException($"The file is larger than {maximum} bytes.");
    }
}
