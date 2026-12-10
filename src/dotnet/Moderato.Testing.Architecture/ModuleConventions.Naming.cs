using System.Reflection;
using System.Runtime.CompilerServices;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string BooleansRule = "Booleans start with Is, Has or Can.";

    private static readonly string[] BooleanPrefixes = ["Is", "Has", "Can"];

    /// <summary>
    /// Rule: boolean (<c>bool</c>, <c>bool?</c>) properties, fields and method or constructor parameters start with <c>Is</c>, <c>Has</c> or <c>Can</c>
    /// (<c>IsBlocked</c>, <c>isBlocked</c>, <c>_isBlocked</c>). Skipped: names a base type or interface chose, record properties (their constructor parameter is checked),
    /// extension receivers, <c>disposing</c>, compiler-generated members. Locals are not reflected. Also enforced while typing by analyzer MOD0201.
    /// </summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions BooleansUseIsHasCanPrefix()
    {
        var offenders = new List<string>();
        foreach (var type in TypesOf(NeedAny([.. _assemblies.All], BooleansRule)).Where(type => !typeof(Delegate).IsAssignableFrom(type)))
        {
            CheckFields(type, offenders);
            CheckProperties(type, offenders);
            CheckMethods(type, offenders);
        }

        Convention.Require(BooleansRule, offenders);
        return this;
    }

    internal static bool HasBooleanPrefix(string name)
    {
        var trimmed = name.TrimStart('_');
        foreach (var prefix in BooleanPrefixes)
        {
            if (trimmed.Length > prefix.Length
                && trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && (char.IsUpper(trimmed[prefix.Length]) || char.IsDigit(trimmed[prefix.Length])))
            {
                return true;
            }
        }

        return false;
    }

    private static void CheckFields(Type type, List<string> offenders)
    {
        foreach (var field in type.GetFields(AllDeclared).Where(f => !f.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false) && !f.IsSpecialName))
        {
            if (IsBoolean(field.FieldType) && !HasBooleanPrefix(field.Name))
                offenders.Add($"{Describe(type)}.{field.Name}");
        }
    }

    private static void CheckProperties(Type type, List<string> offenders)
    {
        foreach (var property in type.GetProperties(AllDeclared).Where(p => p.GetIndexParameters().Length == 0 && !p.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)))
        {
            if (IsBoolean(property.PropertyType)
                && !HasBooleanPrefix(property.Name)
                && !InheritedDeclarations.IsInherited(property)
                && !IsRecordPositional(type, property))
            {
                offenders.Add($"{Describe(type)}.{property.Name}");
            }
        }
    }

    private static void CheckMethods(Type type, List<string> offenders)
    {
        var methods = type.GetConstructors(AllDeclared).Cast<MethodBase>()
            .Concat(type.GetMethods(AllDeclared).Where(m => !m.IsSpecialName && !m.Name.StartsWith('<', StringComparison.Ordinal) && !InheritedDeclarations.IsInherited(m)));

        foreach (var method in methods.Where(m => !m.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false)))
        {
            var isExtension = method.IsDefined(typeof(ExtensionAttribute), inherit: false);
            foreach (var parameter in method.GetParameters())
            {
                var name = parameter.Name ?? string.Empty;
                var type2 = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
                if (IsBoolean(type2) && !HasBooleanPrefix(name) && name != "disposing" && !(isExtension && parameter.Position == 0))
                    offenders.Add($"{Describe(type)}.{(method.IsConstructor ? ".ctor" : method.Name)}({name})");
            }
        }
    }

    private static bool IsBoolean(Type type) => type == typeof(bool) || type == typeof(bool?);

    private static bool IsRecordPositional(Type type, PropertyInfo property) =>
        type.GetMethod("<Clone>$", AllDeclared) is not null
        && type.GetConstructors(AllDeclared).Any(constructor =>
            constructor.GetParameters().Any(parameter => string.Equals(parameter.Name, property.Name, StringComparison.OrdinalIgnoreCase)));
}
