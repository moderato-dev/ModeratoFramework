using Moderato.Notifications;
using Moderato.Results;

namespace Moderato.Modules.NotificationTemplates.Application;

internal sealed record TemplateTextNotFoundError(string TypeKey, string Channel, string Language)
    : NotFoundError("notification-templates.not-found");

internal sealed record TemplateTextNotEditableError(string TypeKey)
    : RuleViolationError("notification-templates.not-editable");

internal sealed record InvalidTemplateTextError(NotificationTextProblem Problem)
    : InvalidError($"notification-templates.text-{Problem.Code}");

internal union TryTemplateTextError(
    TemplateTextNotFoundError,
    InvalidTemplateTextError);

internal union ChangeTemplateTextError(
    TemplateTextNotFoundError,
    TemplateTextNotEditableError,
    InvalidTemplateTextError,
    StaleVersionError,
    ConcurrencyConflictError)
{
    public static implicit operator ChangeTemplateTextError(TryTemplateTextError error) => error switch
    {
        TemplateTextNotFoundError e => e,
        InvalidTemplateTextError e => e,
    };
}

// The parameters of the texts in locales/*.json.
internal static class NotificationTemplatesErrorMessages
{
    public static IReadOnlyDictionary<string, object?>? GetParameters(DomainError error) => error switch
    {
        InvalidTemplateTextError e => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["name"] = e.Problem.Field ?? e.Problem.Message,
        },
        _ => null,
    };
}
