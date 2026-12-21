using System.Text.Json.Nodes;

namespace Moderato.Cli;

/// <summary>
/// Fills the choices of the generated CLAUDE.md from the answers. The template marks open values with &lt;...&gt;; an
/// undecided answer keeps that placeholder, so the AI working in the app sees what is still to decide.
/// </summary>
internal static class ChoicesTable
{
    private const string DescriptionPlaceholder = "<What the app does, for whom.>";

    public static string Fill(string claudeMd, AppSchema schema, JsonObject answers)
    {
        var name = (string)answers["name"]!;
        string? Title(string property) => schema.Find(property)!.Title((string)answers[property]!);
        string Text(string property) => (string?)answers[property] ?? "";

        var lines = claudeMd.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var background = (bool)answers["worker"]!
            ? $"the worker host (`src/{name}.Worker`)"
            : "the web host (`Host:BackgroundWork`)";
        SetRow(
            lines,
            "Hosting",
            value => $"{Title("hosting") ?? value[
                ..value.IndexOf(';', StringComparison.Ordinal)]}; background work in {background}");
        SetRow(lines, "Identity provider · sign-in", value => (string?)answers["auth"] switch
        {
            null => value,
            "none" => Title("auth")!,
            "fake" or "oidc" when (string?)answers["apiAuth"] == "bearer" => $"{Title("auth")} · bearer tokens",
            _ => $"{Title("auth")} · BFF",
        });
        SetRow(lines, "Default time zone", value => Text("timeZone") is { Length: > 0 } zone ? zone : value);
        SetRow(lines, "Tickets", value => Title("tickets") is { } tickets
            ? $"{tickets}, key {(Text("ticketKey") is { Length: > 0 } key ? key : "<1234>")}"
            : value);

        var text = string.Join('\n', lines);
        return Text("description") is { Length: > 0 } description
            ? text.Replace(DescriptionPlaceholder, description, StringComparison.Ordinal)
            : text;
    }

    private static void SetRow(string[] lines, string choice, Func<string, string> value)
    {
        var prefix = $"|{choice}|";
        var index = Array.FindIndex(lines, l => l.StartsWith(prefix, StringComparison.Ordinal));
        if (index < 0)
            throw new InvalidOperationException(
                $"CLAUDE.md has no '{choice}' row in its choices table; the app template and the CLI disagree.");

        lines[index] = $"{prefix}{value(lines[index][prefix.Length..^1])}|";
    }
}
