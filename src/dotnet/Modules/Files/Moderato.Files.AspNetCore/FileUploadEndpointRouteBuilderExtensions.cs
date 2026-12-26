using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Files.Abstractions;

namespace Moderato.Files.AspNetCore;

/// <summary>Maps the endpoints of an upload.</summary>
public static class FileUploadEndpointRouteBuilderExtensions
{
    /// <summary>Maps the steps of <paramref name="upload"/> under <paramref name="pattern"/>: <c>POST</c> (start),
    /// <c>PUT {fileId}/content</c>, <c>POST {fileId}/complete</c> after a <c>PUT</c> straight to the storage,
    /// <c>GET {fileId}</c> (progress) and <c>GET {fileId}/preview</c> (clean image). Add
    /// <c>RequireAuthorization(...)</c>: an upload needs a signed-in user.</summary>
    /// <returns>The group of the endpoints.</returns>
    public static RouteGroupBuilder MapFileUpload(
        this IEndpointRouteBuilder app,
        [StringSyntax("Route")] string pattern,
        FileUpload upload)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(upload);

        var group = app.MapGroup(pattern);
        var name = NameOf(upload);
        group.MapPost(
                "/",
                (StartFileUploadRequest request, HttpContext context) => StartAsync(upload, request, context))
            .WithName($"Start{name}Upload")
            .Produces<StartedFileUploadResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapPut(
                "/{fileId:guid}/content",
                (Guid fileId, HttpContext context) => WriteAsync(upload, fileId, context))
            .WithName($"Send{name}Content")
            .WithMetadata(new MaximumSize(upload.MaxSize), new DisableRequestTimeoutAttribute())
            .Accepts<Stream>("*/*")
            .ProducesContentAnswer();
        group.MapPost(
                "/{fileId:guid}/complete",
                (Guid fileId, HttpContext context) => UploadsOf(context)
                    .CompleteAsync(upload, fileId, context.RequestAborted)
                    .ToResult(file => TypedResults.Ok(FileUploadResponse.Of(file))))
            .WithName($"Complete{name}Upload")
            .WithMetadata(new DisableRequestTimeoutAttribute())
            .ProducesContentAnswer();
        group.MapGet("/{fileId:guid}", (Guid fileId, HttpContext context) => FindAsync(upload, fileId, context))
            .WithName($"Get{name}Upload")
            .Produces<FileUploadResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet(
                "/{fileId:guid}/preview",
                (Guid fileId, HttpContext context) => PreviewAsync(upload, fileId, context))
            .WithName($"Get{name}Preview");
        return group;
    }

    // events.floorplan-image: EventsFloorplanImage, unique like the purpose.
    private static string NameOf(FileUpload upload) =>
        string.Concat(upload.Purpose.Split('.', '-')
            .Where(word => word.Length > 0)
            .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));

    private static Task<IResult> StartAsync(FileUpload upload, StartFileUploadRequest request, HttpContext context) =>
        UploadsOf(context)
            .StartAsync(upload, request.FileName, request.Size, context.RequestAborted)
            .ToResult(started => TypedResults.Ok(new StartedFileUploadResponse(
                started.FileId,
                started.ExpiresAt,
                started.Link?.Location,
                started.Link?.Headers ?? new Dictionary<string, string>())));

    private static async Task<IResult> WriteAsync(FileUpload upload, Guid fileId, HttpContext context)
    {
        var uploads = UploadsOf(context);
        if (await uploads.FindAsync(upload, fileId, context.RequestAborted) is not { } file)
            return Problems.From(new FileErrors.NotFound(fileId));

        // The server stops at the size the upload started with, not at the largest the action accepts.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = file.Size;
        if (context.Request.ContentLength is { } length && length != file.Size)
            return Problems.From(new FileErrors.SizeMismatch(file.Size));

        return await uploads.WriteAsync(upload, fileId, context.Request.Body, context.RequestAborted)
            .ToResult(written => TypedResults.Ok(FileUploadResponse.Of(written)));
    }

    private static async Task<IResult> FindAsync(FileUpload upload, Guid fileId, HttpContext context) =>
        await UploadsOf(context).FindAsync(upload, fileId, context.RequestAborted) is { } file
            ? TypedResults.Ok(FileUploadResponse.Of(file))
            : Problems.From(new FileErrors.NotFound(fileId));

    private static async Task<FileDownloadResult> PreviewAsync(FileUpload upload, Guid fileId, HttpContext context) =>
        new(await UploadsOf(context).PreviewAsync(upload, fileId, context.RequestAborted), isInline: true);

    private static IFileUploads UploadsOf(HttpContext context)
    {
        var module = context.GetEndpoint()?.Metadata.GetMetadata<ModuleEndpointMetadata>()?.ModuleName
            ?? throw new InvalidOperationException(
                "MapFileUpload works in the endpoints of a module: map it in IModuleWithEndpoints.MapEndpoints.");
        return context.RequestServices.GetRequiredKeyedService<IFileUploads>(module);
    }

    private static RouteHandlerBuilder ProducesContentAnswer(this RouteHandlerBuilder builder) =>
        builder.Produces<FileUploadResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private sealed class MaximumSize(
        long bytes
    ) : IRequestSizeLimitMetadata
    {
        public long? MaxRequestBodySize => bytes;
    }
}
