using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

/// <summary>
/// Validatable info from data annotations, by reflection, cached per type. Services are never walked.
/// </summary>
internal sealed class DataAnnotationsResolver(
    IServiceProviderIsService? services
) : IValidatableInfoResolver
{
    private readonly ConcurrentDictionary<Type, DataAnnotationsTypeInfo?> _types = new();

    public bool TryGetValidatableTypeInfo(Type type, [NotNullWhen(true)] out IValidatableTypeInfo? validatableTypeInfo)
    {
        validatableTypeInfo = GetTypeInfo(type);
        return validatableTypeInfo is not null;
    }

    public bool TryGetValidatableParameterInfo(
        ParameterInfo parameterInfo,
        [NotNullWhen(true)] out IValidatableParameterInfo? validatableParameterInfo)
    {
        validatableParameterInfo = null;
        if (parameterInfo.Name is null || IsService(parameterInfo) || ValidatableTypes.IsSkipped(parameterInfo))
            return false;

        var attributes = parameterInfo.GetCustomAttributes<ValidationAttribute>(inherit: true).ToArray();
        var type = Nullable.GetUnderlyingType(parameterInfo.ParameterType) ?? parameterInfo.ParameterType;
        var isValidatable = GetTypeInfo(
            type) is not null || ValidatableTypes.ElementType(type) is { } element && GetTypeInfo(
            element) is not null;
        if (attributes.Length == 0 && !isValidatable)
            return false;

        validatableParameterInfo = new DataAnnotationsParameterInfo(
            parameterInfo.Name,
            ValidatableTypes.DisplayName(parameterInfo),
            attributes);
        return true;
    }

    private DataAnnotationsTypeInfo? GetTypeInfo(Type type) =>
        _types.GetOrAdd(
            type,
            candidate => services?.IsService(candidate) != true && ValidatableTypes.IsValidatable(candidate)
                ? new DataAnnotationsTypeInfo(candidate)
                : null);

    private bool IsService(ParameterInfo parameter) =>
        parameter.IsDefined(typeof(FromServicesAttribute), inherit: true)
        || parameter.IsDefined(typeof(FromKeyedServicesAttribute), inherit: true)
        || parameter.GetCustomAttributes(inherit: true).OfType<IFromServiceMetadata>().Any()
        || services?.IsService(parameter.ParameterType) == true;
}
