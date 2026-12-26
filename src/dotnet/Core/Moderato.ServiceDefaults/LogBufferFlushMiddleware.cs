using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.Buffering;
using Microsoft.Extensions.Options;

namespace Moderato.ServiceDefaults;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the framework (UseMiddleware or dependency injection).")]
internal sealed class LogBufferFlushMiddleware(
    RequestDelegate next,
    PerRequestLogBuffer buffer,
    IOptions<ModeratoServiceDefaultsOptions> options
)
{
    private readonly int _flushFrom = options.Value.LogBuffering.FlushFromStatusCode;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch
        {
            buffer.Flush();
            throw;
        }

        if (context.Response.StatusCode >= _flushFrom)
            buffer.Flush();
    }
}
