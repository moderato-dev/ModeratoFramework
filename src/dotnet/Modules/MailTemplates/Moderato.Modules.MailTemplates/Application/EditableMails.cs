using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Mail.Abstractions;
using Moderato.Mail.Templates;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Application;

// What the host chose with AddMailTemplatesModule(...).
internal sealed record EditableMailChoices(
    IReadOnlyList<string> Languages,
    IReadOnlyDictionary<string, MailTextEditors> Editors,
    MailTextEditors? OtherEditors
);

// The Markdown mails of the app and who may change each.
internal sealed class EditableMails(
    MailTemplateCatalog catalog,
    EditableMailChoices choices
)
{
    private readonly Lazy<IReadOnlyDictionary<string, MailTemplateInfo>> _mails = new(
        () => catalog.All().Where(mail => mail.IsMarkdown).ToDictionary(mail => mail.Name, StringComparer.Ordinal));

    public IReadOnlyList<string> Languages => choices.Languages;

    public MailTextEditors? EditorsOf(string mailType) =>
        choices.Editors.TryGetValue(mailType, out var editors) ? editors : choices.OtherEditors;

    public bool IsEditableBy(string mailType, MailTextEditors editor) =>
        EditorsOf(mailType) is { } editors && editors.HasFlag(editor);

    // The platform also sees the mails it does not change; a tenant only its own.
    public IReadOnlyList<MailTemplateInfo> VisibleTo(MailTextEditors editor) =>
    [
        .. _mails.Value.Values
            .Where(mail => editor == MailTextEditors.PlatformAdmin || IsEditableBy(mail.Name, editor))
            .OrderBy(mail => mail.Name, StringComparer.Ordinal),
    ];

    public MailTemplateInfo? Find(string mailType, string language, MailTextEditors editor) =>
        Languages.Contains(language) ? VisibleTo(editor).FirstOrDefault(mail => mail.Name == mailType) : null;

    public void Check(bool hasTenants)
    {
        if (choices.Editors.Keys.FirstOrDefault(name => !_mails.Value.ContainsKey(name)) is { } unknown)
        {
            throw new InvalidOperationException(
                $"Mail type '{unknown}' has no text to change: register it with services.AddMailTemplate<T>() and "
                + $"let it implement {nameof(IMarkdownMail)}.");
        }

        var open = _mails.Value.Keys.Where(name => EditorsOf(name) is null).Order(StringComparer.Ordinal).ToList();
        if (open.Count > 0)
        {
            throw new InvalidOperationException(
                $"Nobody chose who may change these mails: {string.Join(", ", open)}. Add texts.EditableBy<T>(...) for "
                + "each, or texts.OthersEditableBy(MailTextEditors.None). There is no default.");
        }

        foreach (var name in _mails.Value.Keys)
        {
            if (!hasTenants && IsEditableBy(name, MailTextEditors.TenantAdmin))
            {
                throw new InvalidOperationException(
                    $"Mail '{name}' can be changed by {nameof(MailTextEditors.TenantAdmin)}, but the app has no "
                    + $"tenants: choose {nameof(MailTextEditors.PlatformAdmin)}.");
            }

            // Throws for a mail type whose sample cannot be made: here, not in front of an admin.
            if (EditorsOf(name) != MailTextEditors.None)
                catalog.Original(name, Languages[0]);
        }
    }
}

// No scope, so no database: the build starts the host without a connection string to write the OpenAPI document.
internal sealed class EditableMailsCheck(
    IServiceProvider services
) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (services.GetService<Moderato.Mail.MailTemplates>() is null)
        {
            throw new InvalidOperationException(
                "The mail template module needs the mail module in the same host: add builder.AddMailModule(...).");
        }

        services.GetRequiredService<EditableMails>().Check(MailTextScopes.HasTenants(services));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
