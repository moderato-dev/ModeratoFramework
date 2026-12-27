using System.Reflection;
using Moderato.Contracts;
using Moderato.Messaging.Abstractions;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string HandlersRule = "A use-case handler implements IQueryHandler<TQuery, TResult> or "
        + "ICommandHandler<TCommand, TResult> and has no other public method (ADR-0072).";
    private const string OneRepositoryRule = "A use-case handler writes through one repository: one SaveChanges per "
        + "use case (ADR-0021). Change another aggregate from an integration event.";

    private static readonly string[] WritePrefixes = ["Save", "Add", "Update", "Delete", "Remove"];

    // By name: this package stays free of ASP.NET Core.
    private const string AuthorizationHandler = "Microsoft.AspNetCore.Authorization.IAuthorizationHandler";

    /// <summary>Rule: a handler (a non-abstract class named <c>*Handler</c> in the Application assembly) implements
    /// <see cref="IQueryHandler{TQuery, TResult}"/> or <see cref="ICommandHandler{TCommand, TResult}"/>, and nothing
    /// else is public (ADR-0072). An ASP.NET Core authorization handler is skipped, as are
    /// <paramref name="exceptions"/>.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions HandlersImplementTheContract(params Type[] exceptions)
    {
        ArgumentNullException.ThrowIfNull(exceptions);
        var offenders = TypesOf(Need(_assemblies.ApplicationAssemblies, "Application", HandlersRule))
            .Where(type => type is { IsClass: true, IsAbstract: false } && !exceptions.Contains(type))
            .Where(type => type.Name.EndsWith("Handler", StringComparison.Ordinal))
            .Where(type => type.GetInterfaces().All(contract => contract.FullName != AuthorizationHandler))
            .SelectMany(ContractProblems);

        Convention.Require(HandlersRule, offenders);
        return this;
    }

    /// <summary>Rule: a use-case handler (<c>IQueryHandler</c>, <c>ICommandHandler</c> or
    /// <c>IIntegrationEventHandler&lt;T&gt;</c> in the Application assembly) writes through one repository, so one <c>SaveChanges</c> (ADR-0021). Private methods and
    /// lambdas count; two saves in one method: analyzer MOD0405. <paramref name="exceptions"/> save more on
    /// purpose.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions HandlersWriteThroughOneRepository(params Type[] exceptions)
    {
        ArgumentNullException.ThrowIfNull(exceptions);
        var offenders = TypesOf(Need(_assemblies.ApplicationAssemblies, "Application", OneRepositoryRule))
            .Where(type => type is { IsClass: true, IsAbstract: false } && !exceptions.Contains(type))
            .Where(IsUseCaseHandler)
            .Select(type => (Type: type, Repositories: WrittenRepositories(type)))
            .Where(handler => handler.Repositories.Count > 1)
            .Select(handler => $"{Describe(handler.Type)} writes through {string.Join(", ", handler.Repositories)}");

        Convention.Require(OneRepositoryRule, offenders);
        return this;
    }

    private static IEnumerable<string> ContractProblems(Type handler)
    {
        var contracts = handler.GetInterfaces().Where(IsHandlerContract).ToList();
        if (contracts.Count == 0)
            return [$"{Describe(handler)} implements neither"];

        var fromContract = contracts
            .SelectMany(contract => handler.GetInterfaceMap(contract).TargetMethods)
            .ToHashSet();
        return handler
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName && !fromContract.Contains(method))
            .Select(method => $"{Describe(handler)}.{method.Name} is beside the contract");
    }

    private static bool IsHandlerContract(Type contract) => contract.IsGenericType
        && (contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)
        || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>));

    private static bool IsUseCaseHandler(Type type) =>
        type.GetInterfaces().Any(contract => IsHandlerContract(contract)
            || (contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)));

    private static List<string> WrittenRepositories(Type handler) =>
    [
        .. TypeUsage.Calls(handler)
            .Where(call => call.DeclaringType is { } type
                && RepositoryName(type).EndsWith("Repository", StringComparison.Ordinal))
            .Where(call => call.Name.EndsWith("Async", StringComparison.Ordinal)
                && WritePrefixes.Any(prefix => call.Name.StartsWith(prefix, StringComparison.Ordinal)))
            .Select(call => call.DeclaringType!)
            .Distinct()
            .Select(NameWithArguments)
            .Order(StringComparer.Ordinal),
    ];

    // IUnitRepository<Venue> is IUnitRepository`1 in reflection.
    private static string RepositoryName(Type type) => type.Name.Split('`')[0];

    private static string NameWithArguments(Type type) => type.IsGenericType
        ? $"{RepositoryName(type)}<{string.Join(", ", type.GetGenericArguments().Select(argument => argument.Name))}>"
        : type.Name;
}
