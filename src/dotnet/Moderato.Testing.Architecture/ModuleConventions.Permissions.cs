using System.Reflection;
using System.Text.RegularExpressions;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string PermissionNamesRule = "Permissions are <module>.<area>.<action> (area optional), lowercase "
        + "kebab-case segments, prefixed with the module name; the module's are those of <Module>Permissions "
            + "(constants and All) (ADR-0039).";

    /// <summary>
    /// Rule: every permission of the module is <c>&lt;module&gt;.&lt;area&gt;.&lt;action&gt;</c> or the module-wide
    /// <c>&lt;module&gt;.&lt;action&gt;</c>: lowercase kebab-case segments, the first equal to
    /// <paramref name="module"/>. The module's permissions are what its <c>&lt;Module&gt;Permissions</c> class in
    /// <c>Application.Contracts</c> declares (exactly that name, e.g. <c>BankingPermissions</c>, <c>ticket-desk</c> →
    /// <c>TicketDeskPermissions</c>): its <c>public const string</c>s and the values of its static <c>All</c>, which
    /// lists the feature template's <c>&lt;UseCase&gt;Permissions.Required</c>. No such class is a configuration error,
    /// not a pass; an empty one (a new module) passes.
    /// </summary>
    /// <param name="module">The module name, <c>&lt;Module&gt;Names.Module</c> (e.g.
    /// <c>BankingNames.Module</c>).</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions PermissionNamesFollowTheFormat(string module)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(module);
        var className = string.Concat(module.Split('-').Select(part => part.Length == 0
            ? part
            : char.ToUpperInvariant(part[0]) + part[1..])) + "Permissions";
        var classes = TypesOf(
            Need(
                _assemblies.ApplicationContractsAssemblies,
                nameof(ModuleAssemblies.ApplicationContracts),
                PermissionNamesRule))
            .Where(type => (type.IsPublic || type.IsNestedPublic) && type.Name == className)
            .ToList();
        if (classes.Count == 0)
            throw new InvalidOperationException(
                $"{PermissionNamesRule} found no public {className} class in Application.Contracts.");

        var permissions = classes.SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(field => field.IsLiteral && field.FieldType == typeof(string))
                .Select(
                    field => (Member: $"{Describe(type)}.{field.Name}", Value: (string)field.GetRawConstantValue()!))
                .Concat(ListedInAll(type)))
            .ToList();
        Convention.Require(PermissionNamesRule, permissions
            .Where(permission => !IsPermissionName(permission.Value, module))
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
