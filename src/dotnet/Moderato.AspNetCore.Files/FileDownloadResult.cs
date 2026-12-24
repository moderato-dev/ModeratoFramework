using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.Net.Http.Headers;
using Moderato.Files.Abstractions;

namespace Moderato.AspNetCore.Files;

/// <summary>The answer of a download endpoint: the file as an attachment, a redirect to the storage, or 404. Never
/// cached: every click checks the access again.</summary>
public sealed class FileDownloadResult : IResult, IEndpointMetadataProvider
{
    private readonly DeliveredFile? _file;

    internal FileDownloadResult(DeliveredFile? file) => _file = file;

    /// <inheritdoc/>
    public Task ExecuteAsync(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        if (_file is null)
            return TypedResults.Problem(statusCode: StatusCodes.Status404NotFound).ExecuteAsync(httpContext);

        var headers = httpContext.Response.GetTypedHeaders();
        headers.CacheControl = new CacheControlHeaderValue { NoStore = true, Private = true };
        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        return SendAsync(httpContext, _file.File, _file.Download);
    }

    static void IEndpointMetadataProvider.PopulateMetadata(MethodInfo method, EndpointBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // The timeout would cut off a large file or a slow connection halfway.
        builder.Metadata.Add(new DisableRequestTimeoutAttribute());
        builder.Metadata.Add(new ProducesResponseTypeMetadata(
            StatusCodes.Status200OK,
            typeof(Stream),
            ["application/octet-stream"]));
        builder.Metadata.Add(new ProducesResponseTypeMetadata(StatusCodes.Status302Found));
        builder.Metadata.Add(new ProducesResponseTypeMetadata(
            StatusCodes.Status404NotFound,
            typeof(Microsoft.AspNetCore.Mvc.ProblemDetails),
            ["application/problem+json"]));
    }

    private static Task SendAsync(HttpContext httpContext, StoredFile file, FileDownload download) =>
        download switch
        {
            FileContent content => StreamAsync(httpContext, file, content),
            FileRedirect redirect => TypedResults.Redirect(redirect.Location.AbsoluteUri).ExecuteAsync(httpContext),
            FileMissing => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound).ExecuteAsync(httpContext),
        };

    private static Task StreamAsync(HttpContext context, StoredFile file, FileContent content)
    {
        context.Response.ContentLength = content.Length;
        return TypedResults.Stream(content.Stream, file.ContentType, file.Name).ExecuteAsync(context);
    }
}

/// <summary>Answers a download endpoint.</summary>
public static class FileDownloadResultExtensions
{
    /// <summary>Gives the file to the browser: <c>files.DownloadAsync(owner, fileId, ct).ToFileResult()</c>.</summary>
    /// <param name="download">The opened file, or <see langword="null"/> for 404.</param>
    public static async Task<FileDownloadResult> ToFileResult(this Task<DeliveredFile?> download)
    {
        ArgumentNullException.ThrowIfNull(download);
        return new FileDownloadResult(await download);
    }
}
