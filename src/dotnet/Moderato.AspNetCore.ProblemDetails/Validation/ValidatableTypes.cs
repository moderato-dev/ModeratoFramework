using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

/// <summary>
/// Which types are walked: contract types whose graph holds a validation attribute or <see cref="IValidatableObject"/>.
/// </summary>
internal static class ValidatableTypes
{
    private static readonly HashSet<Type> Simple =
    [
        typeof(string), typeof(decimal), typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly),
        typeof(TimeSpan), typeof(Guid), typeof(Uri), typeof(Version), typeof(object),
    ];

    /// <summary>
    /// A type is validatable when it, or a type reachable through its properties or list items, has something to check.
    /// </summary>
    public static bool IsValidatable(Type type) => IsWalked(type) && HasRules(type, []);

    /// <summary>The public readable instance properties that are checked.</summary>
    public static PropertyInfo[] Properties(Type type) =>
        [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(
                property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0
                    && !IsSkipped(
                    property))];

    /// <summary>The item type of a list (not of a string or dictionary), or <see langword="null"/>.</summary>
    public static Type? ElementType(Type type)
    {
        if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type) || IsDictionary(type))
            return null;

        if (type.IsArray)
            return type.GetElementType();

        return type.GetInterfaces().Append(type)
            .FirstOrDefault(
                contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            ?.GetGenericArguments()[0];
    }

    /// <summary>Whether [SkipValidation] is on the member or its type.</summary>
    public static bool IsSkipped(ICustomAttributeProvider member) =>
        member.IsDefined(typeof(SkipValidationAttribute), inherit: true)
        || member is PropertyInfo property && property.PropertyType.IsDefined(
            typeof(SkipValidationAttribute),
            inherit: true)
        || member is ParameterInfo parameter && parameter.ParameterType.IsDefined(
            typeof(SkipValidationAttribute),
            inherit: true);

    /// <summary>The name in messages: [Display(Name)] or [DisplayName], else the member name.</summary>
    public static string DisplayName(ICustomAttributeProvider member) =>
        member.GetCustomAttributes(
            typeof(DisplayAttribute),
            inherit: true).OfType<DisplayAttribute>().FirstOrDefault()?.GetName()
        ?? member.GetCustomAttributes(
            typeof(DisplayNameAttribute),
            inherit: true).OfType<DisplayNameAttribute>().FirstOrDefault()?.DisplayName
        ?? member switch
        {
            PropertyInfo property => property.Name,
            ParameterInfo parameter => parameter.Name ?? string.Empty,
            _ => string.Empty,
        };

    private static bool HasRules(Type type, HashSet<Type> visited)
    {
        if (!visited.Add(type))
            return false;

        if (typeof(IValidatableObject).IsAssignableFrom(type) || type.IsDefined(
            typeof(ValidationAttribute),
            inherit: true))
            return true;

        foreach (var property in Properties(type))
        {
            if (property.IsDefined(typeof(ValidationAttribute), inherit: true))
                return true;

            var propertyType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var walked = ElementType(propertyType) ?? propertyType;
            if (IsWalked(walked) && HasRules(walked, visited))
                return true;
        }

        return false;
    }

    // Framework types (System.*, Microsoft.*) and simple values are never walked; their attributes sit on our
    // properties.
    private static bool IsWalked(Type type) =>
        !type.IsPrimitive
        && !type.IsEnum
        && !type.IsPointer
        && !Simple.Contains(type)
        && Nullable.GetUnderlyingType(type) is null
        && ElementType(type) is null
        && type.Namespace is { } ns
        && !ns.StartsWith("System", StringComparison.Ordinal)
        && !ns.StartsWith("Microsoft", StringComparison.Ordinal);

    private static bool IsDictionary(Type type) =>
        typeof(IDictionary).IsAssignableFrom(type)
        || type.GetInterfaces().Append(type).Any(contract => contract.IsGenericType
            && (contract.GetGenericTypeDefinition() == typeof(IDictionary<,>)
            || contract.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));
}
