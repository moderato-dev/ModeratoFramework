using System.Collections;
using System.Reflection;
using Moderato.Contracts;
using Moderato.Results;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string ToolsRule =
        "A tool for AI clients is a thin adapter: a permission, one use case, a page for a list (ADR-0067).";

    private const string AuthorizeData = "Microsoft.AspNetCore.Authorization.IAuthorizeData";
    private const string AllowAnonymous = "Microsoft.AspNetCore.Authorization.IAllowAnonymous";
    private const string InAppAction = "Moderato.AspNetCore.Mcp.InAppAction";

    /// <summary>Rule: every <c>[McpServerTool]</c> method of the Api assembly names its permission
    /// (<c>[Authorize(Policy = …)]</c>, or <c>[AllowAnonymous]</c>), calls one handler of the Application assembly and
    /// nothing else of the application or domain layer, and answers a list as <see cref="PagedResult{T}"/> with a
    /// <see cref="PageRequest"/>. A tool that answers <c>InAppAction</c> needs no handler.</summary>
    public ModuleConventions ToolsAreThinAdapters()
    {
        var application = Need(_assemblies.ApplicationAssemblies, "Application", ToolsRule).ToHashSet();
        var domain = _assemblies.DomainAssemblies.ToHashSet();
        var offenders = TypesOf(Need(_assemblies.ApiAssemblies, "Api", ToolsRule))
            .SelectMany(ToolsOf)
            .SelectMany(tool => PermissionProblems(tool)
                .Concat(UseCaseProblems(tool, application, domain))
                .Concat(PagingProblems(tool))
                .Select(problem => $"{Describe(tool.DeclaringType!)}.{tool.Name} {problem}"));

        Convention.Require(ToolsRule, offenders);
        return this;
    }

    private static IEnumerable<MethodInfo> ToolsOf(Type type) => type
        .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.DeclaredOnly)
        .Where(method => method.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == ToolAttribute));

    private static IEnumerable<string> PermissionProblems(MethodInfo tool)
    {
        var attributes = tool.CustomAttributes.Concat(tool.DeclaringType!.CustomAttributes).ToList();
        if (!attributes.Any(attribute => Is(attribute, AllowAnonymous) || (Is(attribute, AuthorizeData)
            && PolicyOf(attribute) is { } policy && !string.IsNullOrWhiteSpace(policy))))
            yield return "names no permission";
    }

    private static bool Is(CustomAttributeData attribute, string contract) =>
        attribute.AttributeType.GetInterfaces().Any(implemented => implemented.FullName == contract);

    private static string? PolicyOf(CustomAttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(argument => argument.MemberName == "Policy").TypedValue.Value as string
        ?? attribute.ConstructorArguments.Select(argument => argument.Value).OfType<string>().FirstOrDefault();

    private static IEnumerable<string> UseCaseProblems(
        MethodInfo tool,
        HashSet<Assembly> application,
        HashSet<Assembly> domain)
    {
        var used = TypeUsage.CallsFrom(tool)
            .Select(call => call.DeclaringType)
            .OfType<Type>()
            .Distinct()
            .ToList();
        var handlers = used
            .Where(type => application.Contains(type.Assembly)
                && type.Name.EndsWith("Handler", StringComparison.Ordinal))
            .ToList();
        if (handlers.Count == 0 && AnswerOf(tool).FullName != InAppAction)
            yield return "calls no use case";
        if (handlers.Count > 1)
        {
            var names = string.Join(", ", handlers.Select(type => type.Name).Order());
            yield return $"calls {handlers.Count} use cases: {names}";
        }

        foreach (var type in used.Except(handlers).Where(type => domain.Contains(type.Assembly)
            || (application.Contains(type.Assembly) && type.IsInterface)))
            yield return $"goes past the use case to {type.Name}";
    }

    private static IEnumerable<string> PagingProblems(MethodInfo tool)
    {
        var answer = AnswerOf(tool);
        var isPage = answer.IsGenericType && answer.GetGenericTypeDefinition() == typeof(PagedResult<>);
        if (isPage && !tool.GetParameters().Any(
            parameter => typeof(PageRequest).IsAssignableFrom(parameter.ParameterType) || parameter.Name == "page"))
            yield return "answers a page the client cannot choose: take a PageRequest";
        if (!isPage && IsList(answer))
            yield return "answers a whole list, not PagedResult<T>";
    }

    // The value in Task<Result<T, TError>>, or the type itself.
    private static Type AnswerOf(MethodInfo tool)
    {
        var type = tool.ReturnType;
        while (type.IsGenericType && type.GetGenericTypeDefinition() is var definition
            && (definition == typeof(Task<>) || definition == typeof(ValueTask<>) || definition == typeof(Result<,>)))
            type = type.GetGenericArguments()[0];

        return type;
    }

    // Content of the SDK (ContentBlock, AIContent) is what the tool wrote itself, not a list of the app.
    private static bool IsList(Type type) =>
        type != typeof(string) && type != typeof(byte[]) && typeof(IEnumerable).IsAssignableFrom(type)
        && !typeof(IDictionary).IsAssignableFrom(type)
        && !type.GetInterfaces().Append(type).Any(contract => contract.IsGenericType
            && (contract.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)
                || (contract.GetGenericTypeDefinition() == typeof(IEnumerable<>)
                    && contract.GetGenericArguments()[0].Namespace is "ModelContextProtocol.Protocol"
                        or "Microsoft.Extensions.AI")));
}
