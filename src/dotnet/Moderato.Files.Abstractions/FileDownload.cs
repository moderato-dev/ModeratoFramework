namespace Moderato.Files.Abstractions;

/// <summary>What a download gives, by the delivery the host chose for the container: the content, which the app
/// streams, or a redirect to a short-lived storage link; or that there is no such file.</summary>
public union FileDownload(FileContent, FileRedirect, FileMissing);

/// <summary>The bytes of a file. The caller disposes the stream.</summary>
/// <param name="Stream">The content, read once from start to end.</param>
/// <param name="Length">The number of bytes.</param>
public sealed record FileContent(Stream Stream, long Length);

/// <summary>There is no such file.</summary>
public sealed record FileMissing;

/// <summary>A storage link that works for whoever holds it until it expires: redirect to it, never store or show it.
/// </summary>
/// <param name="Location">The signed link.</param>
/// <param name="ExpiresAt">When it stops working.</param>
public sealed record FileRedirect(Uri Location, DateTimeOffset ExpiresAt);
