using System.Reflection;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string OnlyInAppRule = "A use case with [OnlyInApp] stays in the app: no tool or resource for AI "
        + "clients uses its handler, and no endpoint with it takes an access token. A tool answers with a link into "
        + "the app instead (AppLinks.DoInAppAsync).";

    private const string OnlyInAppAttribute = "Moderato.Authorization.OnlyInAppAttribute";
    private const string AccessTokenExtensions =
        "Moderato.AspNetCore.Endpoints.AcceptAccessTokenEndpointConventionBuilderExtensions";

    // Matched by name: the rule needs neither the MCP SDK nor ASP.NET Core.
    private const string ToolAttribute = "ModelContextProtocol.Server.McpServerToolAttribute";
    private static readonly string[] McpAttributes =
    [
        ToolAttribute,
        "ModelContextProtocol.Server.McpServerResourceAttribute",
    ];

    /// <summary>Rule: no tool or resource for AI clients in the Api assembly uses the handler of a use case marked
    /// <c>[OnlyInApp]</c>, also not through another class of that assembly, and no endpoint with such a handler takes
    /// an access token (ADR-0067).</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions OnlyInAppUseCasesStayInTheApp()
    {
        var types = TypesOf(Need(_assemblies.ApiAssemblies, "Api", OnlyInAppRule))
            .Where(type => type.DeclaringType is null)
            .ToList();
        var own = types.ToHashSet();
        var offenders = types.Where(type => IsForAi(type) || TakesAccessToken(type))
            .SelectMany(type => Reachable(type, own)
                .Where(IsOnlyInApp)
                .Select(handler => $"{Describe(type)} uses {handler.Name}"));

        Convention.Require(OnlyInAppRule, offenders);
        return this;
    }

    private static bool IsForAi(Type type) => type
        .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
        .Any(method => method.CustomAttributes.Any(
            attribute => McpAttributes.Contains(attribute.AttributeType.FullName, StringComparer.Ordinal)));

    private static bool TakesAccessToken(Type type) =>
        TypeUsage.Calls(type).Any(call => call.DeclaringType?.FullName == AccessTokenExtensions);

    private static bool IsOnlyInApp(Type type) =>
        type.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == OnlyInAppAttribute);

    // What a type uses, and what the classes of the same assembly it uses do.
    private static HashSet<Type> Reachable(Type start, HashSet<Type> own)
    {
        var found = new HashSet<Type>();
        var open = new Stack<Type>([start]);
        while (open.TryPop(out var type))
        {
            foreach (var used in WithNested(type).SelectMany(TypeUsage.Of))
            {
                var outermost = TypeUsage.Outermost(used);
                if (found.Add(outermost) && own.Contains(outermost))
                    open.Push(outermost);
            }
        }

        return found;
    }

    private static IEnumerable<Type> WithNested(Type type) =>
        type.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic).SelectMany(WithNested).Prepend(type);
}
