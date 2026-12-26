using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Notifications;

namespace Moderato.Modules.NotificationTemplates.Application;

// What the host chose with AddNotificationTemplatesModule(...).
internal sealed record EditableNotificationChoices(
    IReadOnlyList<string> Languages,
    IReadOnlyDictionary<string, TemplateTextEditors> Editors,
    TemplateTextEditors? OtherEditors
);

// The notification types of the app and who may change the text of each.
internal sealed class EditableNotifications(
    NotificationTypes types,
    EditableNotificationChoices choices
)
{
    public IReadOnlyList<string> Languages => choices.Languages;

    public TemplateTextEditors? EditorsOf(string typeKey) =>
        choices.Editors.TryGetValue(typeKey, out var editors) ? editors : choices.OtherEditors;

    public bool IsEditableBy(string typeKey, TemplateTextEditors editor) =>
        EditorsOf(typeKey) is { } editors && editors.HasFlag(editor);

    // The platform also sees the types it does not change; a tenant only its own.
    public IReadOnlyList<NotificationTypeDefinition> VisibleTo(TemplateTextEditors editor) =>
    [
        .. types.All
            .Where(type => editor == TemplateTextEditors.PlatformAdmin || IsEditableBy(type.Key, editor))
            .OrderBy(type => type.Key, StringComparer.Ordinal),
    ];

    public NotificationTypeDefinition? Find(
        string typeKey,
        string channel,
        string language,
        TemplateTextEditors editor) =>
        Languages.Contains(language)
            ? VisibleTo(editor).FirstOrDefault(type => type.Key == typeKey && type.Channels.Contains(channel))
            : null;

    public void Check(bool hasTenants)
    {
        if (choices.Editors.Keys.FirstOrDefault(key => types.Find(key) is null) is { } unknown)
        {
            throw new InvalidOperationException(
                $"Notification type '{unknown}' is not registered: use services.AddNotificationType<T>().");
        }

        var open = types.All.Where(type => EditorsOf(type.Key) is null).Select(type => type.Key)
            .Order(StringComparer.Ordinal).ToList();
        if (open.Count > 0)
        {
            throw new InvalidOperationException(
                $"Nobody chose who may change these notification texts: {string.Join(", ", open)}. Add "
                + "texts.EditableBy<T>(...) for each, or texts.OthersEditableBy(TemplateTextEditors.None). There is no "
                + "default.");
        }

        foreach (var type in types.All)
        {
            if (!hasTenants && IsEditableBy(type.Key, TemplateTextEditors.TenantAdmin))
            {
                throw new InvalidOperationException(
                    $"Notification '{type.Key}' can be changed by {nameof(TemplateTextEditors.TenantAdmin)}, but the "
                    + $"app has no tenants: choose {nameof(TemplateTextEditors.PlatformAdmin)}.");
            }

            // Throws for a type whose sample cannot be made: here, not in front of an admin.
            if (EditorsOf(type.Key) != TemplateTextEditors.None)
                NotificationTextRules.Sample(type);
        }
    }
}

// No scope, so no database: the build starts the host without a connection string to write the OpenAPI document.
internal sealed class EditableNotificationsCheck(
    IServiceProvider services
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (services.GetService<NotificationTypes>() is null)
        {
            throw new InvalidOperationException(
                "The notification template module needs the notifications in the same host: add "
                + "services.AddModeratoNotifications() and the notification types.");
        }

        services.GetRequiredService<EditableNotifications>().Check(TemplateTextScopes.HasTenants(services));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
