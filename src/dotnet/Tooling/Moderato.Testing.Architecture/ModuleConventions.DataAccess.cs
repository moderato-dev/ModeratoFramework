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
    private const string MigrationsNumberedRule = "A migration class sits in the Migrations folder of its "
        + "Database.Migrations assembly and is named M_<yyyyMMdd>_<nnnn>_<Name> after its "
        + "[Migration(yyyy_MM_dd_nnnn)] version: the order shows in the file and class names.";
    private const string MigrationAttributeName = "FluentMigrator.MigrationAttribute";
    private const string DirectMappingRule = "EF Core maps the aggregate itself: no <Aggregate>Row class, no ToDomain "
        + "copy (ADR-0050); a separate persistence model is named on purpose.";
    private const int MaxTypeDepth = 8;
    private const BindingFlags AllDeclared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>Rule: no <c>IQueryable</c> (or a type implementing it, such as <c>DbSet&lt;T&gt;</c>, also inside
    /// <c>Task&lt;&gt;</c> or arrays) in a non-private member of a type named <c>*Repository</c>, an interface of the
    /// Domain assembly (a port) or a public type of the Application.Contracts assembly. Also enforced while typing by
    /// analyzer MOD0401.</summary>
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

    /// <summary>Rule: no Infrastructure type is a second shape of an aggregate (ADR-0050): no
    /// <c>&lt;Aggregate&gt;Row</c>, no <c>ToDomain</c> outside a repository.
    /// <paramref name="separatePersistenceModels"/> are kept on purpose; say why in the repository.</summary>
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

    /// <summary>Rule: every <c>&lt;Module&gt;.Database.Migrations</c> assembly carries <c>[assembly:
    /// ModuleMigrationsAssembly(typeof(&lt;M&gt;Migrations), ...)]</c> and that type is declared in the same assembly.
    /// Without the marker the Migrator's generated list silently skips the module (ADR-0005).</summary>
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

    /// <summary>Rule: every FluentMigrator migration of a <c>&lt;Module&gt;.Database.Migrations</c> assembly is named
    /// <c>M_&lt;yyyyMMdd&gt;_&lt;nnnn&gt;_&lt;Name&gt;</c> after its version (<c>[Migration(2026_12_23_0002)]</c> is
    /// <c>M_20261223_0002_&lt;Name&gt;</c>) and lives in a namespace ending in <c>.Migrations</c> (the Migrations
    /// folder). The version attribute stays the truth; a name that differs from it is an error.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions MigrationsAreNumbered()
    {
        var offenders = new List<string>();
        foreach (var assembly in Need(_assemblies.MigrationsAssemblies, "Migrations", MigrationsNumberedRule))
        {
            foreach (var type in assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract))
            {
                var attribute = type.GetCustomAttributesData().FirstOrDefault(
                    data => data.AttributeType.FullName == MigrationAttributeName);
                if (attribute?.ConstructorArguments[0].Value is not long version)
                    continue;

                var prefix = $"M_{version / 10000:D8}_{version % 10000:D4}_";
                if (!type.Name.StartsWith(prefix, StringComparison.Ordinal))
                    offenders.Add($"{Describe(type)} is not named {prefix}<Name>");
                else if (type.Namespace?.EndsWith(".Migrations", StringComparison.Ordinal) != true)
                    offenders.Add($"{Describe(type)} is not in a Migrations folder (namespace ...Migrations)");
            }
        }

        Convention.Require(MigrationsNumberedRule, offenders);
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
