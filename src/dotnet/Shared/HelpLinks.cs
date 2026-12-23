namespace Moderato;

// Linked into every Roslyn component: one place for the base URL.
internal static class HelpLinks
{
    private const string References = "https://github.com/moderato-dev/ModeratoFramework/blob/main/claude/plugins/"
        + "moderato-dotnet/skills/packages/references/";

    public static string For(string package, string id) => References + package + ".md#" + id;
}
