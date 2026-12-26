using Moderato.Contracts;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Notifications;

namespace Moderato.Modules.NotificationTemplates.Application;

internal static class TemplateTextMappings
{
    public static NotificationTextOverride ToText(this TemplateTextVersion version) =>
        new(version.Title!, version.Body!);

    public static NotificationTextOverride ToText(this TemplateTextRequest request) =>
        new(request.Title, request.Body);

    public static TemplateTextOrigin ToOrigin(this TemplateTextVersion? inUse) => inUse switch
    {
        null => TemplateTextOrigin.Original,
        { TenantId: null } => TemplateTextOrigin.Platform,
        _ => TemplateTextOrigin.Tenant,
    };

    public static TemplateTextField ToItem(this NotificationTextField field) => new()
    {
        Name = field.Name,
        Type = field.Type,
    };

    public static PagedResult<TemplateTextVersionItem> ToItems(
        this PagedResult<TemplateTextVersion> versions,
        IReadOnlyDictionary<string, string> names) =>
        new(
            [.. versions.Items.Select(version => new TemplateTextVersionItem
            {
                Version = version.Number,
                Title = version.Title,
                Body = version.Body,
                ChangedAt = version.ChangedAt,
                ChangedBy = version.ChangedBy is { } id ? names.GetValueOrDefault(id, id) : null,
            })],
            versions.Page,
            versions.PageSize,
            versions.TotalItems);
}
