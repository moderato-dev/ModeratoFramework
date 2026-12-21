using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

/// <summary>A handler parameter: its own attributes (key = parameter name), then its type or list items.</summary>
internal sealed class DataAnnotationsParameterInfo(
    string name,
    string displayName,
    ValidationAttribute[] attributes
) : IValidatableParameterInfo
{
    private static readonly object NoContainer = new();

    public void Validate(object? value, ValidateContext context) =>
        ValidateAsync(value, context, CancellationToken.None).GetAwaiter().GetResult();

    public async Task ValidateAsync(object? value, ValidateContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var path = ValueValidator.Combine(context.CurrentValidationPath, name);
        var validationContext = new ValidationContext(NoContainer, context.ServiceProvider, items: null)
        {
            MemberName = name,
            DisplayName = displayName
        };
        if (ValueValidator.CheckAttributes(value, validationContext, attributes, path, context))
            return;

        // A body or [AsParameters] object keeps the parent path (errors read "Name", not "request.Name"); list items
        // are "name[0]".
        if (value is not null && context.ValidationOptions.TryGetValidatableTypeInfo(value.GetType(), out var typeInfo))
            await typeInfo.ValidateAsync(value, context, cancellationToken).ConfigureAwait(false);
        else
            await ValueValidator.CheckNestedAsync(value, path, context, cancellationToken).ConfigureAwait(false);
    }
}
