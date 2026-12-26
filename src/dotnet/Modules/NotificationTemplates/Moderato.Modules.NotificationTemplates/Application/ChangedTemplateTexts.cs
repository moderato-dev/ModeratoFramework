using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Notifications;

namespace Moderato.Modules.NotificationTemplates.Application;

// The text a notification is sent with. A layer that may no longer change the type does not count, whatever it stored.
internal sealed class ChangedTemplateTexts(
    ITemplateTextStore store,
    EditableNotifications types
) : INotificationTextSource
{
    public async Task<NotificationTextOverride?> FindAsync(
        string typeKey,
        string channel,
        string language,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        if (types.EditorsOf(typeKey) is null or TemplateTextEditors.None)
            return null;

        var stored = await store.CurrentAsync(tenantId, typeKey, channel, LanguageOf(language), cancellationToken)
            .ConfigureAwait(false);
        return InUse(stored, typeKey)?.ToText();
    }

    public TemplateTextVersion? InUse(IReadOnlyList<TemplateTextVersion> stored, string typeKey) =>
        stored
            .Where(text => text.Body is not null)
            .Where(text => types.IsEditableBy(typeKey, new TemplateTextScope(text.TenantId).Editor))
            .MaxBy(text => text.TenantId is not null);

    // nl-BE uses the text for nl, unless the app has one for nl-BE.
    private string LanguageOf(string language) =>
        types.Languages.Contains(language) ? language : language.Split('-')[0];
}
