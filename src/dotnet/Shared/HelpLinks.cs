namespace Moderato;

/// <summary>
/// Help links of Moderato diagnostics: the rule's row in its package doc, which says why and cites the ADR. One place
/// for the base, linked into every Roslyn component (analyzers, generators).
/// </summary>
internal static class HelpLinks
{
    private const string References = "https://github.com/moderato-dev/ModeratoFramework/blob/main/claude/plugins/"
        + "moderato-dotnet/skills/packages/references/";

    /// <summary>
    /// The link to the row of <paramref name="id"/> in <paramref name="package"/>'s doc (anchor = the id).
    /// </summary>
    public static string For(string package, string id) => References + package + ".md#" + id;
}
