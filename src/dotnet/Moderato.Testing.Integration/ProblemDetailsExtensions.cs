using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// Reads the Moderato extensions of a Problem Details response: <c>code</c>, <c>parameters</c>, <c>traceId</c>.
/// </summary>
public static class ProblemDetailsExtensions
{
    /// <summary>The error code of a business rule (translation key), e.g. <c>accounts.max-reached</c>.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The code, or <see langword="null"/> when absent.</returns>
    public static string? GetCode(this ProblemDetails problem) => Text(problem, "code");

    /// <summary>The trace ID; every problem has one, a generic 500 only that.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The trace ID, or <see langword="null"/> when absent.</returns>
    public static string? GetTraceId(this ProblemDetails problem) => Text(problem, "traceId");

    /// <summary>Fails unless the problem has the parameter; returns its value.</summary>
    /// <typeparam name="T">The parameter type.</typeparam>
    /// <param name="problem">The problem.</param>
    /// <param name="name">The parameter name as serialized, e.g. <c>maximum</c>.</param>
    /// <returns>The value.</returns>
    public static T? GetParameter<T>(this ProblemDetails problem, string name)
    {
        ArgumentNullException.ThrowIfNull(problem);
        if (problem.Extensions.TryGetValue("parameters", out var parameters)
            && parameters is JsonElement { ValueKind: JsonValueKind.Object } json
            && json.TryGetProperty(name, out var value))
        {
            return value.Deserialize<T>(JsonSerializerOptions.Web);
        }

        Assert.Fail($"The problem has no parameter '{name}'. Parameters: {parameters ?? "none"}.");
        return default;
    }

    private static string? Text(ProblemDetails problem, string name)
    {
        ArgumentNullException.ThrowIfNull(problem);
        return problem.Extensions.TryGetValue(name, out var value)
            ? value is JsonElement { ValueKind: JsonValueKind.String } json ? json.GetString() : value?.ToString()
            : null;
    }
}
