using System.Reflection;
using System.Text.Json.Serialization;

namespace Moderato.Testing.Architecture;

public sealed partial class ModuleConventions
{
    private const string EnumsRule = "Enums are strings on the wire.";

    /// <summary>Rule: every enum a contract carries (a property of a type of the Application.Contracts assembly, at any
    /// depth) is written as its name: <c>[JsonConverter(typeof(JsonStringEnumConverter&lt;T&gt;))]</c> on the enum, or
    /// on the property for an enum of another package.</summary>
    /// <returns>This object, to chain.</returns>
    public ModuleConventions EnumsAreStringsOnTheWire()
    {
        var pending = new Queue<Type>(
            TypesOf(Need(_assemblies.ApplicationContractsAssemblies, "ApplicationContracts", EnumsRule))
                .Where(type => !type.IsEnum && !HasConverter(type)));
        var seen = pending.ToHashSet();
        var offenders = new List<string>();
        while (pending.TryDequeue(out var type))
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!IsOnTheWire(property))
                    continue;

                foreach (var part in PartsOf(property.PropertyType).Where(part => !HasConverter(part)))
                {
                    if (part.IsEnum)
                    {
                        offenders.Add($"{Describe(type)}.{property.Name}: {part.Name} goes out as a number, add "
                            + $"[JsonConverter(typeof(JsonStringEnumConverter<{part.Name}>))]");
                    }
                    else if (!IsPlatformType(part) && seen.Add(part))
                    {
                        pending.Enqueue(part);
                    }
                }
            }
        }

        Convention.Require(EnumsRule, offenders);
        return this;
    }

    private static bool IsOnTheWire(PropertyInfo property) =>
        property.GetIndexParameters().Length == 0
        && property.GetCustomAttribute<JsonIgnoreAttribute>() is not { Condition: JsonIgnoreCondition.Always }
        && !HasConverter(property);

    // Another converter than the number one: it decides what goes out.
    private static bool HasConverter(MemberInfo member) =>
        member.GetCustomAttribute<JsonConverterAttribute>(inherit: false) is { } attribute
        && (attribute.ConverterType is not { IsGenericType: true } converter
            || converter.GetGenericTypeDefinition() != typeof(JsonNumberEnumConverter<>));

    // The type itself, or what a nullable, array, list or dictionary holds. A dictionary key is always written as text.
    private static IEnumerable<Type> PartsOf(Type type)
    {
        if (type.GetElementType() is { } element)
            return PartsOf(element);

        if (!type.IsGenericType)
            return [type];

        var arguments = type.GetGenericArguments();
        var isDictionary = arguments.Length == 2
            && type.GetInterfaces().Append(type).Any(contract => contract.IsGenericType
                && contract.GetGenericTypeDefinition() is { } definition
                && (definition == typeof(IDictionary<,>) || definition == typeof(IReadOnlyDictionary<,>)));
        return arguments.Skip(isDictionary ? 1 : 0).SelectMany(PartsOf).Append(type);
    }

    private static bool IsPlatformType(Type type)
    {
        var assembly = type.Assembly.GetName().Name ?? string.Empty;
        return type.IsGenericParameter
            || assembly.StartsWith("System", StringComparison.Ordinal)
            || assembly.StartsWith("Microsoft.", StringComparison.Ordinal);
    }
}
