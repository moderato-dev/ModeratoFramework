using System.Reflection;
using System.Text.RegularExpressions;
using Moderato.Modularity;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string PermissionNamesRule = "Permissions are <module>.<area>.<action> (area optional), lowercase "
        + "kebab-case segments, prefixed with the module name in kebab-case; the module's are those of "
        + "<Module>Permissions (constants and All) (ADR-0039).";

    /// <summary>Rule: every permission in the module's <c>&lt;Module&gt;Permissions</c> class is
    /// <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c> or <c>&lt;module&gt;.&lt;action&gt;</c>, in kebab-case. A
    /// missing class is a configuration error; an empty one passes.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions PermissionNamesFollowTheFormat(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var className = module.Replace("-", "", StringComparison.Ordinal) + "Permissions";
        var classes = TypesOf(
            Need(
                _assemblies.ApplicationContractsAssemblies,
                nameof(ModuleAssemblies.ApplicationContracts),
                PermissionNamesRule))
            .Where(type => (type.IsPublic || type.IsNestedPublic)
                && string.Equals(type.Name, className, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (classes.Count == 0)
            throw new InvalidOperationException(
                $"{PermissionNamesRule} found no public {char.ToUpperInvariant(className[0])}{className[1..]} class in "
                + "Application.Contracts.");

        var permissions = classes.SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(
                    field => (Member: $"{Describe(type)}.{field.Name}", Value: (string)field.GetRawConstantValue()!))
                .Concat(ListedInAll(type)))
            .ToList();
        var prefix = ModuleName.ToKebabCase(module);
        Convention.Require(PermissionNamesRule, permissions
            .Where(permission => !IsPermissionName(permission.Value, prefix))
            .Select(permission => $"{permission.Member} = \"{permission.Value}\""));
        return this;
    }

    private static IEnumerable<(string Member, string Value)> ListedInAll(Type type) =>
        type.GetProperty("All", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) is IEnumerable<string> all
            ? all.Select(permission => (Member: $"{Describe(type)}.All", Value: permission))
            : [];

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
