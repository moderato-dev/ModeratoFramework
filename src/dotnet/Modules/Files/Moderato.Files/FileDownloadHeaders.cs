namespace Moderato.Files;

/// <summary>What a storage link tells the browser: always an attachment, never opened in the page.</summary>
/// <param name="FileName">The name the user saves the file under.</param>
/// <param name="ContentType">The media type (<c>application/pdf</c>).</param>
public sealed record FileDownloadHeaders(string FileName, string ContentType);
