using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.ProblemDetails;

/// <summary>
/// Runs for every problem ASP.NET Core writes: never echoes raw input (JSON reader messages), adds the exception only
/// where enabled. <c>traceId</c> is added by ASP.NET Core itself.
/// </summary>
internal sealed class ProblemDetailsCustomizer(IOptions<ModeratoProblemDetailsOptions> options, IHostEnvironment? environment)
    : IConfigureOptions<ProblemDetailsOptions>
{
    internal const string InvalidBody = "The request body is not valid JSON for this request.";
    internal const string InvalidValue = "The value is not valid.";

    public void Configure(ProblemDetailsOptions options)
    {
        var previous = options.CustomizeProblemDetails;
        options.CustomizeProblemDetails = context =>
        {
            previous?.Invoke(context);
            Customize(context);
        };
    }

    private void Customize(ProblemDetailsContext context)
    {
        if (context.ProblemDetails is HttpValidationProblemDetails validation)
            HideReaderMessages(validation.Errors);

        if (context.Exception is { } exception && IsExceptionDetailIncluded)
            context.ProblemDetails.Extensions[ProblemMembers.Exception] = new ExceptionDetail(exception.GetType().FullName ?? exception.GetType().Name, exception.Message, exception.StackTrace);
    }

    private bool IsExceptionDetailIncluded => options.Value.IsExceptionDetailIncluded ?? environment?.IsDevelopment() == true;

    // System.Text.Json errors are keyed by JSON path ("$", "$.name") and quote input, CLR type names and positions.
    private static void HideReaderMessages(IDictionary<string, string[]> errors)
    {
        foreach (var key in errors.Keys.Where(key => key.StartsWith('$', StringComparison.Ordinal)).ToList())
            errors[key] = [key == "$" ? InvalidBody : InvalidValue];
    }

    private sealed record ExceptionDetail(string Type, string Message, string? StackTrace);
}
