using System.Net;
using ModelContextProtocol.Client;
using Xunit.Sdk;

namespace Moderato.Testing.Integration.Mcp.Tests;

public sealed class CallingToolsInATest
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_client_calls_the_tools_of_a_module_as_a_test_user()
    {
        await using var host = await NotesModule.StartAsync();
        await using var ai = await ConnectAsync(host, NotesModule.Read);

        var answer = await ai.CallToolAsync("get_note", Arguments("noteId", 1), cancellationToken: Cancel);

        Assert.Equal(new Note(1, "Café"), answer.AssertAnswer<Note>());
    }

    [Fact]
    public async Task An_error_of_the_use_case_is_asserted_by_its_code()
    {
        await using var host = await NotesModule.StartAsync();
        await using var ai = await ConnectAsync(host, NotesModule.Read);

        var answer = await ai.CallToolAsync("get_note", Arguments("noteId", 2), cancellationToken: Cancel);

        answer.AssertError("notes.unknown");
        Assert.Contains("notes.unknown", Fails(() => answer.AssertAnswer<Note>()), StringComparison.Ordinal);
        Assert.Contains("notes.unknown", Fails(() => answer.AssertError("notes.other")), StringComparison.Ordinal);
        Assert.Contains(
            "'noteId'",
            Fails(() => answer.AssertError("notes.unknown", "noteId")),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_error_about_an_argument_is_asserted_with_its_field()
    {
        await using var host = await NotesModule.StartAsync();
        await using var ai = await ConnectAsync(host, NotesModule.Write);

        var answer = await ai.CallToolAsync(
            "write_note",
            Arguments("text", new string('a', 51)),
            cancellationToken: Cancel);

        answer.AssertError("mcp.value-invalid", "text");
    }

    [Fact]
    public async Task An_answer_is_no_error()
    {
        await using var host = await NotesModule.StartAsync();
        await using var ai = await ConnectAsync(host, NotesModule.Read);

        var answer = await ai.CallToolAsync("get_note", Arguments("noteId", 1), cancellationToken: Cancel);

        Assert.Contains("got an answer", Fails(() => answer.AssertError("notes.unknown")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tool_without_the_permission_is_refused()
    {
        await using var host = await NotesModule.StartAsync();
        await using var ai = await ConnectAsync(host, NotesModule.Read);

        await ai.AssertRefusedAsync("write_note", Cancel);
        await Assert.ThrowsAnyAsync<XunitException>(() => ai.AssertRefusedAsync("get_note", Cancel));
    }

    [Fact]
    public async Task Without_a_user_there_is_no_connection()
    {
        await using var host = await NotesModule.StartAsync();

        var refused = await Assert.ThrowsAsync<HttpRequestException>(
            () => host.CreateAnonymousClient().ConnectMcpAsync(McpTestClientExtensions.ModuleEndpoint, Cancel));

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    private static Task<McpClient> ConnectAsync(ModuleHost host, params string[] permissions) =>
        host.CreateClientAs(user => user.WithPermissions(permissions))
            .ConnectMcpAsync(McpTestClientExtensions.ModuleEndpoint, Cancel);

    private static Dictionary<string, object?> Arguments(string name, object? value) => new() { [name] = value };

    private static string Fails(Action assertion) => Assert.ThrowsAny<XunitException>(assertion).Message;
}
