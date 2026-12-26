using System.Collections;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

internal static class ValueValidator
{
    public static bool CheckAttributes(
        object? value,
        ValidationContext validationContext,
        IReadOnlyList<ValidationAttribute> attributes,
        string path,
        ValidateContext context)
    {
        var required = attributes.OfType<RequiredAttribute>().FirstOrDefault();
        if (required is not null && Report(required, value, path, validationContext, context))
            return true;

        var hasErrors = false;
        foreach (var attribute in attributes.Where(attribute => attribute is not RequiredAttribute))
            hasErrors |= Report(attribute, value, path, validationContext, context);
        return hasErrors;
    }

    public static async Task CheckNestedAsync(
        object? value,
        string path,
        ValidateContext context,
        CancellationToken cancellationToken)
    {
        if (value is null or string or IQueryable)
            return;

        var options = context.ValidationOptions;
        if (options.TryGetValidatableTypeInfo(value.GetType(), out var nested))
        {
            await WithPathAsync(
                context,
                path,
                () => nested.ValidateAsync(value, context, cancellationToken)).ConfigureAwait(false);
            return;
        }

        if (value is not IEnumerable items || ValidatableTypes.ElementType(
            value.GetType()) is not { } element || !MayHoldValidatable(
            element,
            options))
            return;

        var index = 0;
        foreach (var item in items)
        {
            if (item is not null && options.TryGetValidatableTypeInfo(item.GetType(), out var itemInfo))
                await WithPathAsync(
                    context,
                    $"{path}[{index}]",
                    () => itemInfo.ValidateAsync(item, context, cancellationToken)).ConfigureAwait(false);
            index++;
        }
    }

    public static void Report(ValidationResult result, string path, object container, ValidateContext context)
    {
        var members = result.MemberNames.Where(member => !string.IsNullOrEmpty(member)).ToList();
        if (members.Count == 0)
        {
            Add(context, path, path, result.ErrorMessage, container);
            return;
        }

        foreach (var member in members)
            Add(context, member, Combine(path, member), result.ErrorMessage, container);
    }

    public static string Combine(string prefix, string name) =>
        string.IsNullOrEmpty(prefix) ? name : $"{prefix}.{name}";

    private static bool Report(
        ValidationAttribute attribute,
        object? value,
        string path,
        ValidationContext validationContext,
        ValidateContext context)
    {
        var result = attribute.GetValidationResult(value, validationContext);
        if (result is null || result == ValidationResult.Success)
            return false;

        if (result.ErrorMessage is { } text && AnnotationMessages.Of(attribute, value) is { } message)
            context.ServiceProvider?.GetService<AnnotationMessages>()?.Add(path, text, message);

        Add(context, validationContext.MemberName ?? path, path, result.ErrorMessage, validationContext.ObjectInstance);
        return true;
    }

    private static void Add(ValidateContext context, string name, string path, string? message, object? container) =>
        context.AddValidationError(new ValidationError
        {
            Name = name,
            Path = path,
            ErrorMessage = message ?? $"The field {name} is invalid.",
            Container = container,
        });

    private static bool MayHoldValidatable(Type element, ValidationOptions options) =>
        element.IsInterface || element.IsAbstract || element == typeof(object) || options.TryGetValidatableTypeInfo(
            element,
            out _);

    private static async Task WithPathAsync(ValidateContext context, string path, Func<Task> validate)
    {
        var previous = context.CurrentValidationPath;
        context.CurrentValidationPath = path;
        try
        {
            await validate().ConfigureAwait(false);
        }
        finally
        {
            context.CurrentValidationPath = previous;
        }
    }
}
