using System.Reflection;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string HandlersRule = "Handlers take a CancellationToken.";

    // By name: this package stays free of ASP.NET Core.
    private const string AuthorizationHandler = "Microsoft.AspNetCore.Authorization.IAuthorizationHandler";

    /// <summary>
    /// Rule: every public method of a handler (a non-abstract class named <c>*Handler</c> in the Application assembly)
    /// takes a <see cref="CancellationToken"/>. Forwarding it is checked by <c>CA2016</c>.
    /// An ASP.NET Core authorization handler (<c>IAuthorizationHandler</c>) is no use-case handler: it is skipped.
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions HandlersTakeCancellationToken()
    {
        var assemblies = Need(_assemblies.ApplicationAssemblies, "Application", HandlersRule);
        var offenders = TypesOf(assemblies)
            .Where(
                type => type is { IsClass: true, IsAbstract: false } && type.Name.EndsWith(
                    "Handler",
                    StringComparison.Ordinal))
            .Where(type => type.GetInterfaces().All(contract => contract.FullName != AuthorizationHandler))
            .SelectMany(type => type
                .GetMethods(
                    BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsSpecialName)
                .Where(
                    method => method.GetParameters().All(
                        parameter => parameter.ParameterType != typeof(CancellationToken)))
                .Select(method => $"{Describe(type)}.{method.Name}"));

        Convention.Require(HandlersRule, offenders);
        return this;
    }
}
