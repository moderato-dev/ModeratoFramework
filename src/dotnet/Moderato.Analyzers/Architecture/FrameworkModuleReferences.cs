namespace Moderato.Analyzers.Architecture;

// ADR-0004: a module audits through Moderato.Auditing, so the audit module can move out of the process. The same rule as
// ModuleConventions in Moderato.Testing.Architecture: change both together.
internal static class FrameworkModuleReferences
{
    private const string Prefix = "Moderato.Modules.";

    public static bool IsForbidden(string name) =>
        name.StartsWith(Prefix, StringComparison.Ordinal)
        && (ModuleOf(name) == Prefix + "Audit" || !name.EndsWith(".Contracts", StringComparison.Ordinal));

    public static string ModuleOf(string name) => Prefix + name.Substring(Prefix.Length).Split('.')[0];
}
