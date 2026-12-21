using System.Reflection;
using Moderato.Domain;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string QueryableRule = "Repositories, domain ports and public contracts never expose IQueryable.";
    private const string MigrationsMarkerRule = "A module's Database.Migrations assembly carries [assembly: "
        + "ModuleMigrationsAssembly(typeof(<M>Migrations), ...)] and the type is in that assembly, or the Migrator "
            + "skips the module.";
    private const string MigrationsMarkerName = "Moderato.Migrations.ModuleMigrationsAssemblyAttribute";
    private const string DirectMappingRule = "EF Core maps the aggregate itself: no <Aggregate>Row class, no ToDomain "
        + "copy (ADR-0050); a separate persistence model is named on purpose.";
    private const int MaxTypeDepth = 8;
    private const BindingFlags AllDeclared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>
    /// Rule: no <c>IQueryable</c> (or a type implementing it, such as <c>DbSet&lt;T&gt;</c>, also inside
    /// <c>Task&lt;&gt;</c> or arrays) in a non-private member of a type named <c>*Repository</c>, an interface of the
    /// Domain assembly (a port) or a public type of the Application.Contracts assembly. Also enforced while typing by
    /// analyzer MOD0401.
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions RepositoriesDoNotExposeIQueryable()
    {
        NeedAny([.. _assemblies.All], QueryableRule);
        var offenders = new List<string>();

        CheckQueryable(
            TypesOf(_assemblies.All).Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)),
            isPublicApi: false,
            offenders);
        CheckQueryable(
            TypesOf(_assemblies.DomainAssemblies).Where(type => type.IsInterface),
            isPublicApi: false,
            offenders);
        CheckQueryable(
            TypesOf(_assemblies.ApplicationContractsAssemblies).Where(type => type.IsVisible),
            isPublicApi: true,
            offenders);

        Convention.Require(QueryableRule, offenders);
        return this;
    }

    /// <summary>
    /// Rule: no Infrastructure type is a second shape of an aggregate (ADR-0050): a type named
    /// <c>&lt;Aggregate&gt;Row</c> for an aggregate (a non-abstract <see cref="AggregateRoot"/> of the Domain
    /// assembly), or a type other than a <c>*Repository</c> with a <c>ToDomain</c>
    /// method returning one. A hand-serialized JSON column is analyzer MOD0403.
    /// </summary>
    /// <param name="separatePersistenceModels">Row types kept on purpose (legacy table, event-sourced snapshot); say
    /// why in the repository's summary.</param>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions AggregatesAreMappedDirectly(params Type[] separatePersistenceModels)
    {
        ArgumentNullException.ThrowIfNull(separatePersistenceModels);
        var allowed = separatePersistenceModels.ToHashSet();
        var aggregates = TypesOf(Need(_assemblies.DomainAssemblies, "Domain", DirectMappingRule))
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(AggregateRoot).IsAssignableFrom(type))
            .ToHashSet();
        var rowNames = aggregates.Select(type => type.Name + "Row").ToHashSet(StringComparer.Ordinal);

        var offenders = TypesOf(Need(_assemblies.InfrastructureAssemblies, "Infrastructure", DirectMappingRule))
            .Where(type => type.IsClass && !allowed.Contains(type))
            .Where(type => rowNames.Contains(type.Name) || CopiesToDomain(type, aggregates))
            .Select(type => $"{Describe(type)} is a second shape of an aggregate");

        Convention.Require(DirectMappingRule, offenders);
        return this;
    }

    /// <summary>
    /// Rule: every <c>&lt;Module&gt;.Database.Migrations</c> assembly carries <c>[assembly:
    /// ModuleMigrationsAssembly(typeof(&lt;M&gt;Migrations), ...)]</c>
    /// and that type is declared in the same assembly. Without the marker the Migrator's generated list silently skips
    /// the module (ADR-0005).
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions MigrationsAssemblyIsMarked()
    {
        var offenders = new List<string>();
        foreach (var assembly in Need(_assemblies.MigrationsAssemblies, "Migrations", MigrationsMarkerRule))
        {
            var marker = assembly.GetCustomAttributesData().FirstOrDefault(
                data => data.AttributeType.FullName == MigrationsMarkerName);
            var name = assembly.GetName().Name;
            if (marker is null)
                offenders.Add($"{name}: no [assembly: ModuleMigrationsAssembly(...)]");
            else if (marker.ConstructorArguments.Count > 0 && marker.ConstructorArguments[
                0].Value is Type migrations && migrations.Assembly != assembly)
                offenders.Add(
                    $"{name}: the marker names {Describe(migrations)} of {migrations.Assembly.GetName().Name}");
        }

        Convention.Require(MigrationsMarkerRule, offenders);
        return this;
    }

    private static bool CopiesToDomain(Type type, HashSet<Type> aggregates) =>
        !type.Name.EndsWith("Repository", StringComparison.Ordinal)
        && type.GetMethods(AllDeclared).Any(
            method => method.Name == "ToDomain" && aggregates.Contains(method.ReturnType));

    private static void CheckQueryable(IEnumerable<Type> types, bool isPublicApi, List<string> offenders)
    {
        foreach (var type in types)
        {
            foreach (var method in type.GetMethods(AllDeclared).Where(
                m => !m.IsSpecialName && !m.IsPrivate && Included(
                    m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly,
                    isPublicApi) && !InheritedDeclarations.IsInherited(m)))
            {
                if (ExposesQueryable(method.ReturnType, 0) || method.GetParameters().Any(
                    parameter => ExposesQueryable(parameter.ParameterType, 0)))
                    offenders.Add($"{Describe(type)}.{method.Name}");
            }

            foreach (var property in type.GetProperties(AllDeclared).Where(p => !InheritedDeclarations.IsInherited(p)))
            {
                var accessor = property.GetMethod ?? property.SetMethod;
                if (accessor is null || accessor.IsPrivate || !Included(
                    accessor.IsPublic || accessor.IsFamily || accessor.IsFamilyOrAssembly,
                    isPublicApi))
                    continue;

                if (ExposesQueryable(property.PropertyType, 0) || property.GetIndexParameters().Any(
                    parameter => ExposesQueryable(parameter.ParameterType, 0)))
                    offenders.Add($"{Describe(type)}.{property.Name}");
            }

            foreach (var field in type.GetFields(AllDeclared).Where(
                f => !f.IsPrivate && Included(f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly, isPublicApi)))
            {
                if (ExposesQueryable(field.FieldType, 0))
                    offenders.Add($"{Describe(type)}.{field.Name}");
            }
        }
    }

    /// <summary>
    /// Public contracts: only public or protected members count; repositories and ports: every non-private member.
    /// </summary>
    private static bool Included(bool isPublicOrProtected, bool isPublicApi) => !isPublicApi || isPublicOrProtected;

    private static bool ExposesQueryable(Type type, int depth)
    {
        if (depth > MaxTypeDepth)
            return false;

        if (type.HasElementType)
            return ExposesQueryable(type.GetElementType()!, depth + 1);

        if (IsQueryable(type) || type.GetInterfaces().Any(IsQueryable))
            return true;

        return type.IsGenericType && type.GetGenericArguments().Any(argument => ExposesQueryable(argument, depth + 1));
    }

    private static bool IsQueryable(Type type) =>
        type == typeof(IQueryable) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IQueryable<>));
}
