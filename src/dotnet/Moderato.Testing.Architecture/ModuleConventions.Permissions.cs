using System.Reflection;
using System.Text.RegularExpressions;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string PermissionNamesRule = "Permissions are <module>.<area>.<action> (area optional), lowercase kebab-case segments, prefixed with the module name (ADR-0039).";

    /// <summary>
    /// Rule: every permission, a <c>public const string</c> of a <c>*Permissions</c> class in <c>Application.Contracts</c> (<c>BankingPermissions</c>,
    /// the feature template's <c>&lt;Feature&gt;Permissions</c>), is <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c> or the module-wide
    /// <c>&lt;module&gt;.&lt;action&gt;</c>: lowercase kebab-case segments, the first equal to <paramref name="module"/>. No <c>*Permissions</c> class at all
    /// is a configuration error, not a pass; one without constants (a new module) passes.
    /// </summary>
    /// <param name="module">The module name, <c>&lt;Module&gt;Names.Module</c> (e.g. <c>BankingNames.Module</c>).</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions PermissionNamesFollowTheFormat(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var classes = TypesOf(Need(_assemblies.ApplicationContractsAssemblies, nameof(ModuleAssemblies.ApplicationContracts), PermissionNamesRule))
            .Where(type => (type.IsPublic || type.IsNestedPublic) && type.Name.EndsWith("Permissions", StringComparison.Ordinal))
            .ToList();
        if (classes.Count == 0)
            throw new InvalidOperationException($"{PermissionNamesRule} found no public *Permissions class in Application.Contracts.");

        var permissions = classes.SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(field => (Member: $"{Describe(type)}.{field.Name}", Value: (string)field.GetRawConstantValue()!)))
            .ToList();
        Convention.Require(PermissionNamesRule, permissions
            .Where(permission => !IsPermissionName(permission.Value, module))
            .Select(permission => $"{permission.Member} = \"{permission.Value}\""));
        return this;
    }

    internal static bool IsPermissionName(string permission, string module)
    {
        var segments = permission.Split('.');
        return segments.Length is 2 or 3
            && string.Equals(segments[0], module, StringComparison.Ordinal)
            && segments.All(segment => KebabCaseSegment().IsMatch(segment));
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex KebabCaseSegment();
}
