using Moderato.Contracts;
using Moderato.Mail.Abstractions;
using Moderato.Mail.Templates;
using Moderato.Modules.MailTemplates.Api;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Application;

internal static class MailTextMappings
{
    public static MarkdownMailText ToText(this MailTextVersion version) => new(version.Subject!, version.Body!);

    public static MarkdownMailText ToText(this MailTextRequest request) => new(request.Subject, request.Body);

    public static MailTextOrigin ToOrigin(this MailTextVersion? inUse) => inUse switch
    {
        null => MailTextOrigin.Original,
        { TenantId: null } => MailTextOrigin.Platform,
        _ => MailTextOrigin.Tenant,
    };

    public static MailPreviewResponse ToPreview(this MailContent mail) =>
        new() { Subject = mail.Subject, Html = mail.Html!, Text = mail.Text };

    public static MailTextField ToItem(this MailModelField field) => new()
    {
        Name = field.Name,
        Type = field.Type,
        Fields = [.. field.Fields.Select(ToItem)],
    };

    public static PagedResult<MailTextVersionItem> ToItems(
        this PagedResult<MailTextVersion> versions,
        IReadOnlyDictionary<string, string> names) =>
        new(
            [.. versions.Items.Select(version => new MailTextVersionItem
            {
                Version = version.Number,
                Subject = version.Subject,
                Body = version.Body,
                ChangedAt = version.ChangedAt,
                ChangedBy = version.ChangedBy is { } id ? names.GetValueOrDefault(id, id) : null,
            })],
            versions.Page,
            versions.PageSize,
            versions.TotalItems);
}
