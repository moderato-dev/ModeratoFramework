using System.Text.Json;
using ModelContextProtocol.Client;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class DescribingTools
{
    [Theory]
    [InlineData("get_order", true, false)]
    [InlineData("place_order", false, false)]
    [InlineData("delete_order", false, true)]
    [InlineData("preview_order", true, false)]   // its own attribute says it only reads
    [InlineData("export_orders", null, null)]    // nobody said what its permission does
    public async Task The_permission_says_whether_a_tool_reads_changes_or_destroys(
        string name,
        bool? isReadOnly,
        bool? isDestructive) =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var annotations = (await ToolAsync(client, name)).ProtocolTool.Annotations;

            Assert.Equal((isReadOnly, isDestructive), (annotations?.ReadOnlyHint, annotations?.DestructiveHint));
        });

    [Fact]
    public async Task A_tool_describes_its_answer_without_the_errors() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var answer = PropertiesOf((await ToolAsync(client, "get_order")).ProtocolTool.OutputSchema!.Value);
            var nothing = PropertiesOf((await ToolAsync(client, "delete_order")).ProtocolTool.OutputSchema!.Value);
            var page = PropertiesOf((await ToolAsync(client, "find_orders")).ProtocolTool.OutputSchema!.Value);

            Assert.Equal(["customer", "id", "lines"], answer.EnumerateObject().Select(one => one.Name).Order());
            Assert.Equal("uuid", answer.GetProperty("id").GetProperty("format").GetString());
            Assert.Equal("integer", answer.GetProperty("lines").GetProperty("type").GetString());
            Assert.True(nothing.TryGetProperty("isDone", out _));
            Assert.True(page.TryGetProperty("totalItems", out _));
            Assert.Null((await ToolAsync(client, "export_orders")).ProtocolTool.OutputSchema);
        });

    [Fact]
    public async Task An_id_in_the_input_is_the_value_the_client_sends() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var orderId = PropertiesOf((await ToolAsync(client, "get_order")).ProtocolTool.InputSchema)
                .GetProperty("orderId");

            Assert.Equal("string", orderId.GetProperty("type").GetString());
        });

    private static async Task<McpClientTool> ToolAsync(McpClient client, string name) =>
        (await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken))
        .Single(tool => tool.Name == name);

    private static JsonElement PropertiesOf(JsonElement schema) => schema.GetProperty("properties");
}
