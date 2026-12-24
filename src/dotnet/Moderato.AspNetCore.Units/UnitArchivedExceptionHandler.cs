using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Moderato.Units.Abstractions;

namespace Moderato.AspNetCore.Units;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class UnitArchivedExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not UnitArchivedException)
            return false;

        await Problems.Create(
            StatusCodes.Status409Conflict,
            UnitArchivedException.Code,
            "This unit is archived: its data can be read, not changed.").ExecuteAsync(httpContext);
        return true;
    }
}
