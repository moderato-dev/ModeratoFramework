using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.ProblemDetails;

internal sealed class ExceptionStatusCodes : IConfigureOptions<ExceptionHandlerOptions>
{
    public void Configure(ExceptionHandlerOptions options) =>
        options.StatusCodeSelector ??= exception => exception is BadHttpRequestException badRequest
            ? badRequest.StatusCode
            : StatusCodes.Status500InternalServerError;
}
