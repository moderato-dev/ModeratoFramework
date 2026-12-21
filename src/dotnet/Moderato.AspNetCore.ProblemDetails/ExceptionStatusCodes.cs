using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// An unexpected exception is a 500; a <see cref="BadHttpRequestException"/> (unreadable request) keeps its 4xx status.
/// </summary>
internal sealed class ExceptionStatusCodes : IConfigureOptions<ExceptionHandlerOptions>
{
    public void Configure(ExceptionHandlerOptions options) =>
        options.StatusCodeSelector ??= exception => exception is BadHttpRequestException badRequest
            ? badRequest.StatusCode
            : StatusCodes.Status500InternalServerError;
}
