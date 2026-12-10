using System.Reflection;

namespace Moderato.Testing.Architecture;

/// <summary>Members whose name and signature a base type or interface chose, not the declaring type.</summary>
internal static class InheritedDeclarations
{
    public static bool IsInherited(MethodInfo method)
    {
        if (method.GetBaseDefinition() != method)
            return true;

        var type = method.DeclaringType;
        if (type is null || type.IsInterface)
            return false;

        foreach (var contract in type.GetInterfaces())
        {
            if (Array.IndexOf(type.GetInterfaceMap(contract).TargetMethods, method) >= 0)
                return true;
        }

        return false;
    }

    public static bool IsInherited(PropertyInfo property) =>
        (property.GetMethod ?? property.SetMethod) is { } accessor && IsInherited(accessor);
}
