using System.Reflection;
using System.Runtime.Loader;
using Moderato.Contracts;
using Moderato.Domain;
using Moderato.Results;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string EventsRule = "Every integration event is in the AsyncAPI document.";
    private const string ErrorsDocumentedRule = "Every DomainError is documented.";
    private const string ErrorsTranslatedRule = "Every DomainError is translated in every locale.";
    private const string AuditRule = "Every aggregate has an audit configuration.";
    private const string UnitTypeName = "Moderato.Units.Primitives.Unit";

    /// <summary>Rule: every integration event of the Application.Contracts assembly (a non-abstract type implementing
    /// <see cref="IIntegrationEvent"/>, or named <c>*IntegrationEvent</c>) is in the AsyncAPI document. Feed it the
    /// message names of the generated document.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions EveryIntegrationEventIsDocumented(IEnumerable<string> documentedEventNames)
    {
        ArgumentNullException.ThrowIfNull(documentedEventNames);
        var documented = documentedEventNames.ToHashSet(StringComparer.Ordinal);
        var offenders = TypesOf(Need(_assemblies.ApplicationContractsAssemblies, "ApplicationContracts", EventsRule))
            .Where(type => !type.IsAbstract && !type.IsInterface
                && (typeof(IIntegrationEvent).IsAssignableFrom(type) || type.Name.EndsWith(
                    "IntegrationEvent",
                    StringComparison.Ordinal)))
            .Where(type => !documented.Contains(type.Name) && !documented.Contains(Describe(type)))
            .Select(type => $"{Describe(type)} is not in the AsyncAPI document");

        Convention.Require(EventsRule, offenders);
        return this;
    }

    /// <summary>Rule: every <see cref="DomainError"/> code appears in the error documentation.</summary>
    /// <param name="documentedCodes">The codes (<c>accounts.max-reached</c>) the documentation describes.</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions DomainErrorsAreDocumented(IEnumerable<string> documentedCodes)
    {
        ArgumentNullException.ThrowIfNull(documentedCodes);
        var documented = documentedCodes.ToHashSet(StringComparer.Ordinal);
        var offenders = ReadErrors(ErrorsDocumentedRule)
            .Where(error => error.Code is null || !documented.Contains(error.Code))
            .Select(error => error.Code is null
                ? error.Problem
                : $"{Describe(error.Type)} ({error.Code}) is not documented");

        Convention.Require(ErrorsDocumentedRule, offenders);
        return this;
    }

    /// <summary>Rule: every <see cref="DomainError"/> code is a translation key in every locale. Fails when no locale
    /// is given.</summary>
    /// <typeparam name="TKeys">A collection of keys, e.g. an array or a set.</typeparam>
    /// <param name="translationKeysByLocale">The keys of each locale file, by locale (<c>en</c>, <c>nl</c>).</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions DomainErrorsAreTranslated<TKeys>(
        IReadOnlyDictionary<string, TKeys> translationKeysByLocale)
        where TKeys : IEnumerable<string>
    {
        ArgumentNullException.ThrowIfNull(translationKeysByLocale);
        var errors = ReadErrors(ErrorsTranslatedRule);
        var offenders = new List<string>();
        if (translationKeysByLocale.Count == 0)
            offenders.Add("no locale was given, so nothing is translated");

        foreach (var (locale, keys) in translationKeysByLocale)
        {
            var translated = keys.ToHashSet(StringComparer.Ordinal);
            offenders.AddRange(errors
                .Where(error => error.Code is null || !translated.Contains(error.Code))
                .Select(error => error.Code is null
                    ? error.Problem
                    : $"{locale}: {Describe(error.Type)} ({error.Code}) has no translation"));
        }

        Convention.Require(ErrorsTranslatedRule, offenders);
        return this;
    }

    /// <summary>Rule: every aggregate (a non-abstract <see cref="AggregateRoot"/> or unit type) of the Domain assembly
    /// and its Domain.Shared assembly, which is found by its name, has an audit configuration.</summary>
    /// <param name="auditedAggregates">The aggregate types that have an audit configuration.</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions EveryAggregateHasAuditConfiguration(IEnumerable<Type> auditedAggregates)
    {
        ArgumentNullException.ThrowIfNull(auditedAggregates);
        var audited = auditedAggregates.ToHashSet();
        var domain = Need(_assemblies.DomainAssemblies, "Domain", AuditRule);
        var shared = domain.Select(DomainSharedOf).OfType<Assembly>();
        var offenders = TypesOf(domain.Concat(_assemblies.DomainSharedAssemblies).Concat(shared).Distinct())
            .Where(type => type is { IsClass: true, IsAbstract: false } && IsAggregate(type))
            .Where(type => !audited.Contains(type))
            .Select(type => $"{Describe(type)} has no audit configuration");

        Convention.Require(AuditRule, offenders);
        return this;
    }

    // A unit type lives in Domain.Shared and does not inherit AggregateRoot.
    private static bool IsAggregate(Type type)
    {
        if (typeof(AggregateRoot).IsAssignableFrom(type))
            return true;

        for (var parent = type.BaseType; parent is not null; parent = parent.BaseType)
        {
            if (parent.FullName == UnitTypeName)
                return true;
        }

        return false;
    }

    private static Assembly? DomainSharedOf(Assembly domain)
    {
        if (ModuleAssemblyName.TryParse(domain.GetName().Name) is not { Layer: ModuleLayer.Domain } name)
            return null;

        var context = AssemblyLoadContext.GetLoadContext(domain) ?? AssemblyLoadContext.Default;
        try
        {
            return context.LoadFromAssemblyName(new AssemblyName($"{name.Module}.Domain.Shared"));
        }
        catch (FileNotFoundException)
        {
            return null; // a module without a Domain.Shared project
        }
    }

    private List<(Type Type, string? Code, string Problem)> ReadErrors(string rule)
    {
        var assemblies = NeedAny([.. _assemblies.All], rule);
        return [.. TypesOf(assemblies)
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(DomainError).IsAssignableFrom(type))
            .Select(ReadCode)];
    }

    // The code is a constructor argument: the error is built once with default arguments to read it.
    private static (Type Type, string? Code, string Problem) ReadCode(Type type)
    {
        var constructor =
            type.GetConstructors(
                BindingFlags.Public | BindingFlags.Instance).OrderBy(c => c.GetParameters().Length).FirstOrDefault();
        if (constructor is null)
            return (type, null, $"{Describe(type)} has no public constructor, so its code cannot be read");

        try
        {
            var arguments = constructor.GetParameters()
                .Select(parameter => parameter.ParameterType == typeof(string) ? string.Empty
                    : parameter.ParameterType.IsValueType ? Activator.CreateInstance(parameter.ParameterType) : null)
                .ToArray();
            return (type, ((DomainError)constructor.Invoke(arguments)).Code, string.Empty);
        }
        catch (TargetInvocationException exception)
        {
            return (
                type,
                null,
                $"{Describe(type)} could not be built with default arguments to read its code: "
                + $"{exception.InnerException?.Message}");
        }
    }
}
