using Xunit.Sdk;

namespace Moderato.Testing.Integration.Mcp.Tests;

public sealed class KeepingTheToolListInTheRepository : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("mcp-tools").FullName;

    private string Path => System.IO.Path.Combine(_directory, "mcp", "tools.json");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(McpToolList.WriteVariable, null);
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task The_list_that_was_written_is_the_list_of_the_app()
    {
        var tools = await ToolsAsync();
        Write(tools);

        tools.AssertSnapshot(Path);

        var text = await File.ReadAllTextAsync(Path, TestContext.Current.CancellationToken);
        Assert.Equal(["get_note", "write_note"], tools.Tools.Select(tool => tool.Name));
        Assert.Contains("Reads one note.", text, StringComparison.Ordinal);
        Assert.Contains("noteId", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_missing_file_lists_every_tool_and_says_how_to_write_it()
    {
        var tools = await ToolsAsync();

        var message = Fails(() => tools.AssertSnapshot(Path));

        Assert.Contains("get_note: new", message, StringComparison.Ordinal);
        Assert.Contains("MODERATO_WRITE_MCP_TOOLS=1", message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"get_note\"", "\"read_note\"", "get_note: new", "read_note: gone")]
    [InlineData("Reads one note.", "Reads a note.", "get_note: changed (description)", "get_note")]
    [InlineData("\"noteId\"", "\"id\"", "get_note: changed (inputSchema)", "get_note")]
    public async Task A_renamed_or_changed_tool_is_named(string now, string before, string first, string second)
    {
        var tools = await ToolsAsync();
        Write(tools);
        var text = await File.ReadAllTextAsync(Path, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            Path,
            text.Replace(now, before, StringComparison.Ordinal),
            TestContext.Current.CancellationToken);

        var message = Fails(() => tools.AssertSnapshot(Path));

        Assert.Contains(first, message, StringComparison.Ordinal);
        Assert.Contains(second, message, StringComparison.Ordinal);
        Assert.DoesNotContain("write_note", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_app_decides_how_much_an_AI_has_to_read()
    {
        var tools = await ToolsAsync();

        tools.AssertBudget(maximumTools: 2, maximumSize: tools.Size);

        Assert.Contains("2 tools (at most 1)", Fails(() => tools.AssertBudget(1, 10_000)), StringComparison.Ordinal);
        Assert.Contains(
            $"{tools.Size} characters (at most {tools.Size - 1})",
            Fails(() => tools.AssertBudget(2, tools.Size - 1)),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_address_without_an_endpoint_names_those_there_are()
    {
        await using var host = await NotesModule.StartAsync();

        var error = Assert.Throws<InvalidOperationException>(() => McpToolList.Of(host.Services, "/other"));

        Assert.Contains("'/other', only: /mcp", error.Message, StringComparison.Ordinal);
    }

    private static async Task<McpToolList> ToolsAsync()
    {
        await using var host = await NotesModule.StartAsync();
        return McpToolList.Of(host.Services, "/mcp");
    }

    private void Write(McpToolList tools)
    {
        Environment.SetEnvironmentVariable(McpToolList.WriteVariable, "1");
        tools.AssertSnapshot(Path);
        Environment.SetEnvironmentVariable(McpToolList.WriteVariable, null);
    }

    private static string Fails(Action assertion) => Assert.ThrowsAny<XunitException>(assertion).Message;
}
