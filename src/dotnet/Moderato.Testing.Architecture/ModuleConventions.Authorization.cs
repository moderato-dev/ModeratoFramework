using System.Reflection;
using System.Runtime.CompilerServices;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string ResourceChecksRule = "Endpoints leave resource checks to the handler (no "
        + "IAuthorizationService or ICurrentUser in the Api assembly).";

    // Matched by full name: the rule needs neither ASP.NET Core nor Moderato.Context.
    private static readonly HashSet<string> ResourceCheckServices = new(StringComparer.Ordinal)
    {
        "Microsoft.AspNetCore.Authorization.IAuthorizationService",
        "Moderato.Context.ICurrentUser",
    };

    /// <summary>
    /// Rule: no member of the Api assembly (endpoint methods, lambdas, constructors, fields, properties) takes
    /// <c>IAuthorizationService</c> or <c>ICurrentUser</c>. The endpoint checks the permission
    /// (<c>RequireAuthorization</c>); the handler checks the resource, so a message or job gets the same answer
    /// (ADR-0049).
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions EndpointsLeaveResourceChecksToHandlers()
    {
        var assemblies = Need(_assemblies.ApiAssemblies, "Api", ResourceChecksRule);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
            | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var offenders = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMembers(all)
                .Where(TakesAResourceCheckService)
                .Select(member => $"{Describe(Owner(type))}.{(member is ConstructorInfo ? "ctor" : member.Name)}"))
            .Distinct(StringComparer.Ordinal);

        Convention.Require(ResourceChecksRule, offenders);
        return this;
    }

    private static bool TakesAResourceCheckService(MemberInfo member) => member switch
    {
        MethodBase method => method.GetParameters().Any(parameter => IsResourceCheckService(parameter.ParameterType)),
        FieldInfo field => IsResourceCheckService(field.FieldType),
        PropertyInfo property => IsResourceCheckService(property.PropertyType),
        _ => false,
    };

    private static bool IsResourceCheckService(Type type) =>
        type.FullName is { } name && ResourceCheckServices.Contains(name);

    // A lambda or closure is compiler-generated: name the endpoint type that declares it.
    private static Type Owner(Type type)
    {
        while (type.IsDefined(
            typeof(CompilerGeneratedAttribute),
            inherit: false) && type.DeclaringType is { } declaring)
            type = declaring;

        return type;
    }
}
