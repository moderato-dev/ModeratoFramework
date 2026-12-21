using System.Collections;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

/// <summary>
/// The checks shared by parameters and types; errors are keyed like ASP.NET Core does (<c>Name</c>,
/// <c>Holders[1].Email</c>).
/// </summary>
internal static class ValueValidator
{
    /// <summary>
    /// Checks the attributes of one member; a failing <see cref="RequiredAttribute"/> skips the others.
    /// </summary>
    /// <returns>Whether an error was reported.</returns>
    public static bool CheckAttributes(
        object? value,
        ValidationContext validationContext,
        IReadOnlyList<ValidationAttribute> attributes,
        string path,
        ValidateContext context)
    {
        var required = attributes.OfType<RequiredAttribute>().FirstOrDefault();
        if (required is not null && Report(
            required.GetValidationResult(value, validationContext),
            path,
            validationContext,
            context))
            return true;

        var hasErrors = false;
        foreach (var attribute in attributes.Where(attribute => attribute is not RequiredAttribute))
            hasErrors |= Report(
                attribute.GetValidationResult(value, validationContext),
                path,
                validationContext,
                context);
        return hasErrors;
    }

    /// <summary>Validates a nested object, or the items of a list, through every registered resolver.</summary>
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

    /// <summary>
    /// Reports the results of <see cref="IValidatableObject"/> and type-level attributes; members become paths.
    /// </summary>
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

    /// <summary>Joins a parent path and a member name.</summary>
    public static string Combine(string prefix, string name) =>
        string.IsNullOrEmpty(prefix) ? name : $"{prefix}.{name}";

    private static bool Report(
        ValidationResult? result,
        string path,
        ValidationContext validationContext,
        ValidateContext context)
    {
        if (result is null || result == ValidationResult.Success)
            return false;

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
