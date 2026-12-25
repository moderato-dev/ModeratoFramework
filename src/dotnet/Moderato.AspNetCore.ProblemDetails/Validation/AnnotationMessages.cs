using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

internal sealed record AnnotationMessage(string Key, IReadOnlyDictionary<string, object?> Parameters);

// Of one request (scoped): the framework's validation result holds only texts, not which annotation failed.
internal sealed class AnnotationMessages
{
    private readonly Dictionary<(string Field, string Text), AnnotationMessage> _messages = [];

    public void Add(string field, string text, AnnotationMessage message) => _messages[(field, text)] = message;

    public AnnotationMessage? Find(string field, string text) => _messages.GetValueOrDefault((field, text));

    // Null: the app's own attribute or text, which has no key.
    public static AnnotationMessage? Of(ValidationAttribute attribute, object? value)
    {
        if (attribute.ErrorMessageResourceName is not null || HasOwnText(attribute))
            return null;

        var isText = value is string;
        return attribute switch
        {
            RequiredAttribute => Message("validation.required"),
            StringLengthAttribute { MinimumLength: > 0 } a when value is string text && text.Length < a.MinimumLength =>
                Message("validation.too-short", ("minimum", a.MinimumLength)),
            StringLengthAttribute a => Message("validation.too-long", ("maximum", a.MaximumLength)),
            MaxLengthAttribute a => Message(
                isText ? "validation.too-long" : "validation.too-many",
                ("maximum", a.Length)),
            MinLengthAttribute a => Message(
                isText ? "validation.too-short" : "validation.too-few",
                ("minimum", a.Length)),
            RangeAttribute { Minimum: int or double, Maximum: int or double } a => Message(
                "validation.out-of-range",
                ("minimum", Convert.ToDecimal(a.Minimum, CultureInfo.InvariantCulture)),
                ("maximum", Convert.ToDecimal(a.Maximum, CultureInfo.InvariantCulture))),
            EmailAddressAttribute => Message("validation.email"),
            _ when attribute.GetType().Assembly == typeof(ValidationAttribute).Assembly
                && attribute is not CustomValidationAttribute => Message("validation.invalid"),
            _ => null,
        };
    }

    private static bool HasOwnText(ValidationAttribute attribute) => attribute.ErrorMessage is { } text && text
        != attribute switch
        {
            EmailAddressAttribute => new EmailAddressAttribute().ErrorMessage,
            PhoneAttribute => new PhoneAttribute().ErrorMessage,
            UrlAttribute => new UrlAttribute().ErrorMessage,
            CreditCardAttribute => new CreditCardAttribute().ErrorMessage,
            FileExtensionsAttribute => new FileExtensionsAttribute().ErrorMessage,
            _ => null,
        };

    private static AnnotationMessage Message(string key, params (string Name, object Value)[] parameters) =>
        new(key, parameters.ToDictionary(p => p.Name, p => (object?)p.Value, StringComparer.Ordinal));
}
