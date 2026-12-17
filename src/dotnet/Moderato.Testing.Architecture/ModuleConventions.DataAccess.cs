using System.Reflection;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string QueryableRule = "Repositories, domain ports and public contracts never expose IQueryable.";
    private const int MaxTypeDepth = 8;
    private const BindingFlags AllDeclared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>
    /// Rule: no <c>IQueryable</c> (or a type implementing it, such as <c>DbSet&lt;T&gt;</c>, also inside <c>Task&lt;&gt;</c> or arrays) in a non-private member of
    /// a type named <c>*Repository</c>, an interface of the Domain assembly (a port) or a public type of the Application.Contracts assembly.
    /// Also enforced while typing by analyzer MOD0401.
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions RepositoriesDoNotExposeIQueryable()
    {
        NeedAny([.. _assemblies.All], QueryableRule);
        var offenders = new List<string>();

        CheckQueryable(TypesOf(_assemblies.All).Where(type => type.Name.EndsWith("Repository", StringComparison.Ordinal)), isPublicApi: false, offenders);
        CheckQueryable(TypesOf(_assemblies.DomainAssemblies).Where(type => type.IsInterface), isPublicApi: false, offenders);
        CheckQueryable(TypesOf(_assemblies.ApplicationContractsAssemblies).Where(type => type.IsVisible), isPublicApi: true, offenders);

        Convention.Require(QueryableRule, offenders);
        return this;
    }

    private static void CheckQueryable(IEnumerable<Type> types, bool isPublicApi, List<string> offenders)
    {
        foreach (var type in types)
        {
            foreach (var method in type.GetMethods(AllDeclared).Where(m => !m.IsSpecialName && !m.IsPrivate && Included(m.IsPublic || m.IsFamily || m.IsFamilyOrAssembly, isPublicApi) && !InheritedDeclarations.IsInherited(m)))
            {
                if (ExposesQueryable(method.ReturnType, 0) || method.GetParameters().Any(parameter => ExposesQueryable(parameter.ParameterType, 0)))
                    offenders.Add($"{Describe(type)}.{method.Name}");
            }

            foreach (var property in type.GetProperties(AllDeclared).Where(p => !InheritedDeclarations.IsInherited(p)))
            {
                var accessor = property.GetMethod ?? property.SetMethod;
                if (accessor is null || accessor.IsPrivate || !Included(accessor.IsPublic || accessor.IsFamily || accessor.IsFamilyOrAssembly, isPublicApi))
                    continue;

                if (ExposesQueryable(property.PropertyType, 0) || property.GetIndexParameters().Any(parameter => ExposesQueryable(parameter.ParameterType, 0)))
                    offenders.Add($"{Describe(type)}.{property.Name}");
            }

            foreach (var field in type.GetFields(AllDeclared).Where(f => !f.IsPrivate && Included(f.IsPublic || f.IsFamily || f.IsFamilyOrAssembly, isPublicApi)))
            {
                if (ExposesQueryable(field.FieldType, 0))
                    offenders.Add($"{Describe(type)}.{field.Name}");
            }
        }
    }

    /// <summary>Public contracts: only public or protected members count; repositories and ports: every non-private member.</summary>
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
