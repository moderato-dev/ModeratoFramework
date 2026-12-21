using System.Reflection;
using Moderato.Domain;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging.Abstractions;
using Moderato.Results;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string FoldersRule =
        "Folders per aggregate: <Aggregate>/ holds the use cases; domain events in Events/, errors in Errors/ (each "
        + "DomainError nested in a static <Aggregate>Errors class), event handlers in EventHandlers/, jobs in Jobs/; "
            + "no folder per use case.";

    private const string Events = "Events";
    private const string Errors = "Errors";
    private const string EventHandlers = "EventHandlers";
    private const string Jobs = "Jobs";

    /// <summary>
    /// Rule: the namespace (= folder) of a type follows its aggregate (architecture.md, "Folders"). Domain events in
    /// <c>&lt;Domain&gt;.&lt;Aggregate&gt;.Events</c>; errors (a static <c>&lt;Aggregate&gt;Errors</c> class or an
    /// <c>*Error</c> union) in <c>&lt;Domain.Shared&gt;.&lt;Aggregate&gt;.Errors</c>, every <see cref="DomainError"/>
    /// nested in such a class (<c>AccountErrors.NotFound</c>); domain and integration event handlers in
    /// <c>&lt;Application&gt;.&lt;Aggregate&gt;.EventHandlers</c>; jobs and their arguments in
    /// <c>&lt;Application&gt;.&lt;Aggregate&gt;.Jobs</c>; every other Application and Api type in
    /// <c>&lt;Aggregate&gt;</c> itself, so no folder per use case. Checks the configured layers.
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions FoldersFollowTheAggregate()
    {
        NeedAny([.. _assemblies.All], FoldersRule);
        var offenders = new List<string>();

        foreach (var (type, folders) in Placed(_assemblies.DomainAssemblies))
        {
            if (typeof(IDomainEvent).IsAssignableFrom(type) && !type.IsInterface && !IsIn(folders, Events))
                offenders.Add(Describe(type));
        }

        foreach (var (type, folders) in Placed(_assemblies.DomainSharedAssemblies))
        {
            if (IsError(type) && !IsIn(folders, Errors))
                offenders.Add(Describe(type));
        }

        offenders.AddRange(TypesOf(_assemblies.DomainSharedAssemblies)
            .Where(
                type => typeof(DomainError).IsAssignableFrom(
                    type) && !type.IsAbstract && !IsGenerated(type) && !IsErrorsClass(
                    type.DeclaringType))
            .Select(Describe));

        var jobArguments = TypesOf(_assemblies.ApplicationAssemblies).SelectMany(JobArguments).ToHashSet();
        foreach (var (type, folders) in Placed(_assemblies.ApplicationAssemblies))
        {
            var expected = IsEventHandler(type)
                ? EventHandlers
                : IsJob(type) || jobArguments.Contains(type) ? Jobs : null;
            var conforms = expected is null
                ? folders.Length <= 1 || (folders.Length == 2 && folders[1] is EventHandlers or Jobs)
                : IsIn(folders, expected);
            if (!conforms)
                offenders.Add(Describe(type));
        }

        foreach (var (type, folders) in Placed(_assemblies.ApiAssemblies))
        {
            if (folders.Length > 1)
                offenders.Add(Describe(type));
        }

        Convention.Require(FoldersRule, offenders);
        return this;
    }

    private static IEnumerable<(Type Type, string[] Folders)> Placed(IEnumerable<Assembly> assemblies) =>
        TypesOf(assemblies)
            .Where(type => !type.IsNested && !IsGenerated(type) && type.Namespace is not null)
            .Select(type => (type, Folders(type)));

    private static string[] Folders(Type type)
    {
        var root = type.Assembly.GetName().Name ?? string.Empty;
        var ns = type.Namespace!;
        if (string.Equals(ns, root, StringComparison.Ordinal))
            return [];

        return ns.StartsWith(root + ".", StringComparison.Ordinal)
            ? ns[(root.Length + 1)..].Split('.')
            : ns.Split('.');
    }

    private static bool IsIn(string[] folders, string folder) =>
        folders.Length == 2 && string.Equals(folders[1], folder, StringComparison.Ordinal);

    private static bool IsError(Type type) =>
        typeof(DomainError).IsAssignableFrom(type) || IsErrorsClass(type) || (!type.IsInterface && type.Name.EndsWith(
            "Error",
            StringComparison.Ordinal));

    private static bool IsErrorsClass(Type? type) =>
        type is { IsAbstract: true, IsSealed: true } && type.Name.EndsWith("Errors", StringComparison.Ordinal);

    private static bool IsEventHandler(Type type) =>
        type is { IsClass: true, IsAbstract: false }
        && type.GetInterfaces().Any(i => i.IsGenericType
            && (i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>)
            || i.GetGenericTypeDefinition() == typeof(IIntegrationEventHandler<>)));

    private static bool IsJob(Type type) =>
        type is { IsClass: true, IsAbstract: false } && typeof(IJob).IsAssignableFrom(type);

    private static IEnumerable<Type> JobArguments(Type type) =>
        IsJob(type)
            ? type.GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IJob<>)).Select(
                i => i.GetGenericArguments()[0])
            : [];
}
