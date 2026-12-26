using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Moderato.AspNetCore.Mcp;
using Xunit;

namespace Moderato.Testing.Integration.Mcp;

/// <summary>What <c>tools/list</c> of one endpoint tells an AI client: a contract, as the OpenAPI document is, and
/// text the AI reads in every conversation.</summary>
public sealed class McpToolList
{
    /// <summary>Set to <c>1</c>, <see cref="AssertSnapshot"/> writes the file.</summary>
    public const string WriteVariable = "MODERATO_WRITE_MCP_TOOLS";

    private static readonly JsonSerializerOptions Json = new(McpJsonUtilities.DefaultOptions)
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _endpoint;

    private McpToolList(string endpoint, IReadOnlyList<Tool> tools) => (_endpoint, Tools) = (endpoint, tools);

    /// <summary>The tools by name, whatever the permissions of a caller.</summary>
    public IReadOnlyList<Tool> Tools { get; }

    /// <summary>The characters of all names, descriptions and parameters together: about four per token.</summary>
    public int Size => Tools.Sum(tool =>
        tool.Name.Length
        + (tool.Title?.Length ?? 0)
        + (tool.Description?.Length ?? 0)
        + JsonSerializer.Serialize(tool.InputSchema, McpJsonUtilities.DefaultOptions).Length);

    /// <summary>The list of one endpoint of the started app.</summary>
    /// <param name="services">Its services: <c>host.Services</c>.</param>
    /// <param name="endpoint">The address as in <c>MapModeratoMcp("/mcp", …)</c>.</param>
    /// <exception cref="InvalidOperationException">The app maps no such endpoint.</exception>
    public static McpToolList Of(IServiceProvider services, string endpoint) =>
        new(endpoint, McpCatalog.ToolsOf(services, endpoint));

    /// <summary>Fails unless the committed file says the same: a changed name, parameter or description shows in the
    /// review. With <see cref="WriteVariable"/> = <c>1</c> it writes the file instead.</summary>
    /// <param name="path">The file in the repository, e.g. <c>src/Banking.Host/mcp/tools.json</c>.</param>
    public void AssertSnapshot(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (Environment.GetEnvironmentVariable(WriteVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, JsonSerializer.Serialize(Tools, Json) + "\n");
            return;
        }

        var committed = File.Exists(path)
            ? JsonSerializer.Deserialize<List<Tool>>(File.ReadAllText(path), Json) ?? []
            : [];
        var differences = Differences(committed).ToList();
        if (differences.Count > 0)
        {
            Assert.Fail(
                $"The tools of '{_endpoint}' are not those of {path}:{Environment.NewLine}"
                + string.Join(Environment.NewLine, differences.Select(difference => $"  - {difference}"))
                + $"{Environment.NewLine}A renamed or removed tool breaks what users approved in their AI product and "
                + $"what their skills call. Meant so: run this test with {WriteVariable}=1 and commit the file.");
        }
    }

    /// <summary>Fails when the AI has to read more than the app wants to spend on it. The app chooses both.</summary>
    /// <param name="maximumTools">The number of tools.</param>
    /// <param name="maximumSize">The <see cref="Size"/> in characters.</param>
    public void AssertBudget(int maximumTools, int maximumSize)
    {
        if (Tools.Count <= maximumTools && Size <= maximumSize)
            return;

        Assert.Fail(
            $"'{_endpoint}' has {Tools.Count} tools (at most {maximumTools}) of {Size} characters (at most "
            + $"{maximumSize}). Shorten descriptions, join tools, or split them over endpoints; or raise the budget.");
    }

    private IEnumerable<string> Differences(List<Tool> committed)
    {
        var before = committed.ToDictionary(tool => tool.Name, StringComparer.Ordinal);
        foreach (var tool in Tools)
        {
            if (!before.Remove(tool.Name, out var old))
                yield return $"{tool.Name}: new";
            else if (JsonSerializer.Serialize(old, Json) != JsonSerializer.Serialize(tool, Json))
                yield return $"{tool.Name}: changed ({string.Join(", ", ChangedParts(old, tool))})";
        }

        foreach (var name in before.Keys)
            yield return $"{name}: gone";
    }

    private static IEnumerable<string> ChangedParts(Tool old, Tool tool)
    {
        var before = JsonSerializer.SerializeToElement(old, Json);
        var after = JsonSerializer.SerializeToElement(tool, Json);
        return before.EnumerateObject().Concat(after.EnumerateObject())
            .Select(property => property.Name)
            .Distinct(StringComparer.Ordinal)
            .Where(name => TextOf(before, name) != TextOf(after, name));
    }

    private static string? TextOf(JsonElement tool, string name) =>
        tool.TryGetProperty(name, out var value) ? value.GetRawText() : null;
}
