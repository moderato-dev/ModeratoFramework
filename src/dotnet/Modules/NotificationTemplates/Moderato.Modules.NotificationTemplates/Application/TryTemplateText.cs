using Moderato.Notifications;
using Moderato.Results;

namespace Moderato.Modules.NotificationTemplates.Application;

// The preview shows a text with sample values before it is saved.
internal sealed class TryTemplateText(
    EditableNotifications types
)
{
    public Task<Result<NotificationTextOverride, TryTemplateTextError>> PreviewAsync(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        NotificationTextOverride text) =>
        Task.FromResult(Preview(scope, typeKey, channel, language, text));

    private Result<NotificationTextOverride, TryTemplateTextError> Preview(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        NotificationTextOverride text)
    {
        if (types.Find(typeKey, channel, language, scope.Editor) is not { } type)
            return (TryTemplateTextError)new TemplateTextNotFoundError(typeKey, channel, language);

        if (Check(type, text) is [var problem, ..])
            return (TryTemplateTextError)new InvalidTemplateTextError(problem);

        var values = NotificationTextRules.ValuesOf(NotificationTextRules.Sample(type), language);
        return new NotificationTextOverride(
            NotificationTextRules.Render(text.Title, values)!,
            NotificationTextRules.Render(text.Body, values)!);
    }

    public static IReadOnlyList<NotificationTextProblem> Check(
        NotificationTypeDefinition type,
        NotificationTextOverride text)
    {
        var fields = NotificationTextRules.FieldsOf(type);
        return
        [
            .. NotificationTextRules.Check(text.Title, isTitle: true, fields),
            .. NotificationTextRules.Check(text.Body, isTitle: false, fields),
        ];
    }
}
