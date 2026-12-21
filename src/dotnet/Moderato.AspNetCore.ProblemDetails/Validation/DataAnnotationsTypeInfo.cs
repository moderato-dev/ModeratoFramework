using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

/// <summary>
/// One contract type: property attributes (a failing <see cref="RequiredAttribute"/> skips the others), nested objects
/// and list items, then type-level attributes and <see cref="IValidatableObject"/> when the properties are valid.
/// </summary>
internal sealed class DataAnnotationsTypeInfo : IValidatableTypeInfo
{
    private readonly Type _type;
    private readonly ValidatedProperty[] _properties;
    private readonly ValidationAttribute[] _typeAttributes;

    public DataAnnotationsTypeInfo(Type type)
    {
        _type = type;
        _properties = [.. ValidatableTypes.Properties(type).Select(property => new ValidatedProperty(
            property,
            ValidatableTypes.DisplayName(property),
            [.. property.GetCustomAttributes<ValidationAttribute>(inherit: true)]))];
        _typeAttributes = [.. type.GetCustomAttributes<ValidationAttribute>(inherit: true)];
    }

    public void Validate(object? value, ValidateContext context) =>
        ValidateAsync(value, context, CancellationToken.None).GetAwaiter().GetResult();

    public async Task ValidateAsync(object? value, ValidateContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (value is null || context.CurrentDepth >= context.ValidationOptions.MaxDepth)
            return;

        context.CurrentDepth++;
        try
        {
            var prefix = context.CurrentValidationPath;
            var hasErrors = false;
            foreach (var property in _properties)
            {
                var propertyValue = property.Info.GetValue(value);
                var path = ValueValidator.Combine(prefix, property.Info.Name);
                var validationContext = new ValidationContext(value, context.ServiceProvider, items: null)
                {
                    MemberName = property.Info.Name,
                    DisplayName = property.DisplayName,
                };
                hasErrors |= ValueValidator.CheckAttributes(
                    propertyValue,
                    validationContext,
                    property.Attributes,
                    path,
                    context);
                await ValueValidator.CheckNestedAsync(propertyValue, path, context, cancellationToken).ConfigureAwait(
                    false);
            }

            if (!hasErrors)
                CheckObject(value, prefix, context);
        }
        finally
        {
            context.CurrentDepth--;
        }
    }

    public bool TryFindProperty(
        string propertyName,
        ValidationOptions options,
        [NotNullWhen(true)] out IValidatablePropertyInfo? propertyInfo)
    {
        propertyInfo = null;
        return false;
    }

    private void CheckObject(object value, string path, ValidateContext context)
    {
        var validationContext = new ValidationContext(value, context.ServiceProvider, items: null)
        {
            DisplayName = _type.Name
        };
        foreach (var attribute in _typeAttributes)
        {
            if (attribute.GetValidationResult(
                value,
                validationContext) is { } result && result != ValidationResult.Success)
                ValueValidator.Report(result, path, value, context);
        }

        if (value is IValidatableObject validatable)
        {
            foreach (var result in validatable.Validate(validationContext))
                ValueValidator.Report(result, path, value, context);
        }
    }

    private sealed record ValidatedProperty(PropertyInfo Info, string DisplayName, ValidationAttribute[] Attributes);
}
