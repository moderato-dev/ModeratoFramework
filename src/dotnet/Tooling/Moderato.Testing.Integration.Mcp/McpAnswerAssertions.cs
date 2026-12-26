using System.Text.Json;
using ModelContextProtocol.Protocol;
using Xunit;
using Xunit.Sdk;

namespace Moderato.Testing.Integration.Mcp;

/// <summary>Assertions on the answer of a tool: the value, or the error of the use case.</summary>
public static class McpAnswerAssertions
{
    /// <summary>Fails unless the tool succeeded; the message shows its answer.</summary>
    /// <typeparam name="T">What the tool returns.</typeparam>
    /// <param name="answer">The answer.</param>
    /// <param name="options">The JSON of the app; default web JSON.</param>
    /// <returns>The value.</returns>
    public static T AssertAnswer<T>(this CallToolResult answer, JsonSerializerOptions? options = null)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (answer.IsError == true)
            Assert.Fail($"Expected an answer, got an error: {TextOf(answer)}");
        if (answer.StructuredContent is not { } content)
            throw Failure($"The answer has no structured content, only text: {TextOf(answer)}");

        return content.Deserialize<T>(options ?? JsonSerializerOptions.Web)
            ?? throw Failure("The answer is empty.");
    }

    /// <summary>Fails unless the tool answered with this error.</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="code">The code of the error, e.g. <c>accounts.invalid-name</c>.</param>
    /// <param name="field">The argument it is about, e.g. <c>request.name</c>; null: about the call as a whole.</param>
    public static void AssertError(this CallToolResult answer, string code, string? field = null)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (answer.IsError != true)
            Assert.Fail($"Expected the error '{code}', got an answer: {TextOf(answer)}");

        var text = TextOf(answer);
        if (ErrorsIn(text).Contains((code, field)))
            return;

        var subject = field is null ? "the call" : $"'{field}'";
        Assert.Fail($"Expected the error '{code}' about {subject}, got: {text}");
    }

    private static List<(string? Code, string? Field)> ErrorsIn(string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            return document.RootElement.TryGetProperty("errors", out var errors)
                ? [.. errors.EnumerateArray().Select(error => (Property(error, "code"), Property(error, "field")))]
                : [];
        }
        catch (JsonException)
        {
            return []; // an unexpected exception answers with a sentence
        }
    }

    private static string? Property(JsonElement error, string name) =>
        error.TryGetProperty(name, out var value) ? value.GetString() : null;

    private static string TextOf(CallToolResult answer) =>
        string.Join('\n', answer.Content.OfType<TextContentBlock>().Select(block => block.Text));

    private static FailException Failure(string message) => FailException.ForFailure(message);
}
