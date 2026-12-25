using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Threading.Channels;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Moderato.AspNetCore.Mcp.Tests;

public sealed class AnsweringACall
{
    private static readonly object OneLine = new { product = "pen", count = 1 };

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_value_comes_as_text_and_as_structured_content() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var answer = await CallAsync(client, "get_order", new { orderId = OrderTools.Known.Value });

            Assert.NotEqual(true, answer.IsError);
            Assert.Equal("Ada", answer.StructuredContent!.Value.GetProperty("customer").GetString());
            Assert.Equal(answer.StructuredContent.Value.GetRawText(), UsingToolsWithPermissions.TextOf(answer));
        });

    [Fact]
    public async Task A_use_case_without_a_value_says_it_is_done() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var answer = await CallAsync(client, "delete_order", new { orderId = OrderTools.Known.Value });

            Assert.Equal("""{"isDone":true}""", UsingToolsWithPermissions.TextOf(answer));
        });

    [Theory]
    [InlineData("?", "order.customer", "orders.customer-invalid", "Correct the value and call again.")]
    [InlineData("Bob", null, "orders.customer-blocked", "Look up what this refers to")]
    [InlineData("Cleo", null, "orders.too-many", "Change the call so it follows the rule")]
    public async Task An_error_of_the_use_case_names_field_rule_and_solution(
        string customer,
        string? field,
        string code,
        string solution) =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var problem = await FailAsync(
                client,
                "place_order",
                new { order = new { customer, lines = new[] { OneLine } } });

            Assert.Equal((field, code), (problem.Field, problem.Code));
            Assert.NotEmpty(problem.Rule);
            Assert.StartsWith(solution, problem.Solution, StringComparison.Ordinal);
        });

    [Fact]
    public async Task The_kind_of_error_decides_the_solution() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var unknown = await FailAsync(client, "get_order", new { orderId = Guid.CreateVersion7() });
            var sent = await FailAsync(client, "delete_order", new { orderId = Guid.CreateVersion7() });

            Assert.StartsWith("Look up the right id", unknown.Solution, StringComparison.Ordinal);
            Assert.StartsWith("Read the current state first", sent.Solution, StringComparison.Ordinal);
        });

    [Fact]
    public async Task Arguments_that_do_not_fit_are_named_all_at_once() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var answer = await CallAsync(
                client,
                "place_order",
                new
                {
                    order = new
                    {
                        customer = "Leonardo",
                        lines = new[] { OneLine, new { product = "ink", count = 11 } },
                    },
                    urgent = true,
                });

            Assert.Equal(
                ["order.customer", "order.lines[1].count", "urgent"],
                ProblemsIn(answer).Select(problem => problem.Field).Order(StringComparer.Ordinal));
        });

    [Theory]
    [InlineData("get_order", "{}", "orderId", "mcp.argument-missing")]
    [InlineData("add_note", """{"note":null}""", "note", "mcp.argument-missing")]
    [InlineData("get_order", """{"orderId":"not an id"}""", "orderId", "mcp.value-invalid")]
    [InlineData("preview_order", """{"copies":9}""", "copies", "mcp.value-invalid")]
    [InlineData("find_orders", """{"query":{"pageSize":101}}""", "query.pageSize", "mcp.value-invalid")]
    [InlineData(
        "place_order",
        """{"order":{"customer":"Ada","lines":[{"product":"pen","count":"two"}]}}""",
        "order.lines[0].count",
        "mcp.value-invalid")]
    public async Task An_argument_that_does_not_fit_is_named(
        string tool,
        string arguments,
        string field,
        string code) =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var problem = await FailAsync(client, tool, JsonElement.Parse(arguments));

            Assert.Equal((field, code), (problem.Field, problem.Code));
        });

    [Theory]
    [InlineData("get_order", "Leave it out, or use one of: orderId.")]
    [InlineData("export_orders", "Leave it out.")]
    public async Task An_argument_the_tool_does_not_have_names_those_it_has(string tool, string solution) =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var problem = ProblemsIn(await CallAsync(client, tool, new { id = 1 }))
                .Single(problem => problem.Field == "id");

            Assert.Equal(("mcp.argument-unknown", solution), (problem.Code, problem.Solution));
        });

    [Fact]
    public async Task A_list_comes_in_pages_and_says_how_much_there_is() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var first = await CallAsync(client, "find_orders", new { query = new { } });
            var last = await CallAsync(client, "find_orders", new { query = new { page = 3, pageSize = 25 } });

            var page = first.StructuredContent!.Value;
            Assert.Equal(25, page.GetProperty("items").GetArrayLength());
            Assert.Equal(60, page.GetProperty("totalItems").GetInt32());
            Assert.Equal(3, page.GetProperty("totalPages").GetInt32());
            Assert.Equal(3, last.StructuredContent!.Value.GetProperty("page").GetInt32());
            Assert.Contains("Zoë", UsingToolsWithPermissions.TextOf(first), StringComparison.Ordinal);
        });

    [Fact]
    public async Task A_long_call_reports_its_progress() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var reported = new Reported();

            var answer = await client.CallToolAsync("export_orders", progress: reported, cancellationToken: Cancel);

            Assert.Equal("exported", UsingToolsWithPermissions.TextOf(answer));
            Assert.Equal(["Reading", "Writing"], (await reported.NextAsync(2)).Order());
        });

    [Fact]
    public async Task A_resource_with_an_id_reads_its_use_case() =>
        await OrdersApp.WithClientAsync(async client =>
        {
            var known = await client.ReadResourceAsync(ReceiptOf(OrderTools.Known.Value), cancellationToken: Cancel);
            var unknown = await Assert.ThrowsAsync<McpProtocolException>(
                () => client.ReadResourceAsync(ReceiptOf(Guid.CreateVersion7()), cancellationToken: Cancel).AsTask());

            Assert.Single(await client.ListResourceTemplatesAsync(cancellationToken: Cancel));
            Assert.Equal(
                "Receipt of Ada",
                Assert.IsType<TextResourceContents>(Assert.Single(known.Contents)).Text);
            Assert.Contains("orders.unknown", unknown.Message, StringComparison.Ordinal);
        });

    private static Uri ReceiptOf(Guid orderId) => new($"orders://{orderId}/receipt");

    private static ValueTask<CallToolResult> CallAsync(McpClient client, string tool, object arguments) =>
        client.CallToolAsync(tool, OrdersApp.Arguments(arguments), cancellationToken: Cancel);

    private static async Task<Failed> FailAsync(McpClient client, string tool, object arguments) =>
        Assert.Single(ProblemsIn(await CallAsync(client, tool, arguments)));

    private static List<Failed> ProblemsIn(CallToolResult answer)
    {
        Assert.True(answer.IsError);
        // A client checks structured content against the output schema, so an error has none.
        Assert.Null(answer.StructuredContent);
        return JsonElement.Parse(UsingToolsWithPermissions.TextOf(answer)).GetProperty("errors")
            .Deserialize<List<Failed>>(JsonSerializerOptions.Web)!;
    }

    [SuppressMessage("Performance", "CA1812", Justification = "Read from the answer.")]
    private sealed record Failed(
        string? Field,
        string Code,
        string Rule,
        string Solution
    );

    // The client handles notifications side by side: a report can come after a later one, or after the answer.
    private sealed class Reported : IProgress<ProgressNotificationValue>
    {
        private readonly Channel<string?> _messages = Channel.CreateUnbounded<string?>();

        public async Task<IReadOnlyList<string?>> NextAsync(int count) =>
            await _messages.Reader.ReadAllAsync(Cancel).Take(count).ToListAsync(Cancel);

        public void Report(ProgressNotificationValue value) => _messages.Writer.TryWrite(value.Message);
    }
}
