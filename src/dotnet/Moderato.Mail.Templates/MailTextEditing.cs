using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>For an editor of mail texts: the original text, the check of a changed one and its preview with sample
/// data.</summary>
public sealed class MailTextEditing
{
    private readonly MailTemplates _templates;
    private readonly MarkdownMailRenderer _renderer;
    private readonly IOptions<MailOptions> _options;
    private readonly TimeProvider _time;
    private readonly IMailTenantSource? _tenants;

    internal MailTextEditing(
        MailTemplates templates,
        MarkdownMailRenderer renderer,
        IOptions<MailOptions> options,
        TimeProvider time,
        IMailTenantSource? tenants)
    {
        _templates = templates;
        _renderer = renderer;
        _options = options;
        _time = time;
        _tenants = tenants;
    }

    /// <summary>The text of a Markdown mail as the app wrote it.</summary>
    /// <param name="mailType">The name of the mail type.</param>
    /// <param name="language">The language.</param>
    /// <returns>The text with its placeholders.</returns>
    /// <exception cref="InvalidOperationException">Not a registered Markdown mail, or it needs a
    /// <see cref="IMailTemplate{TSelf}.Sample"/>.</exception>
    public MarkdownMailText Original(string mailType, string language) =>
        ((IMarkdownMail)MailSamples.Of(Markdown(mailType))).Text(language);

    /// <summary>Checks a changed text: syntax, known fields, no HTML, nothing an admin may not use.</summary>
    /// <param name="mailType">The name of the mail type.</param>
    /// <param name="text">The changed text.</param>
    /// <returns>The problems; none when the text can be used.</returns>
    /// <exception cref="InvalidOperationException">Not a registered Markdown mail.</exception>
    public IReadOnlyList<MailTextProblem> Check(string mailType, MarkdownMailText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Check(Markdown(mailType).Type, text);
    }

    /// <summary>Writes the mail with sample data, as it would be sent.</summary>
    /// <param name="mailType">The name of the mail type.</param>
    /// <param name="text">A text without problems (<see cref="Check(string, MarkdownMailText)"/>).</param>
    /// <param name="language">The language of the mail.</param>
    /// <param name="recipient">Who looks at it.</param>
    /// <param name="tenantId">The tenant, or <see langword="null"/> for the host scope.</param>
    /// <param name="cancellationToken">Cancels the read of the tenant.</param>
    /// <returns>The mail.</returns>
    /// <exception cref="InvalidOperationException">Not a registered Markdown mail, or it needs a
    /// <see cref="IMailTemplate{TSelf}.Sample"/>.</exception>
    public async Task<MailContent> PreviewAsync(
        string mailType,
        MarkdownMailText text,
        string language,
        MailRecipient recipient,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(recipient);
        var registration = Markdown(mailType);
        var context = await MailContexts.CreateAsync(
            new MailContextRequest(
                recipient,
                language,
                MailSender.System.Profile,
                _options.Value.System!,
                tenantId,
                registration.Kind,
                _time.GetUtcNow()),
            _options.Value,
            _tenants,
            cancellationToken).ConfigureAwait(false);
        return await _renderer.WriteAsync(text, MailSamples.Of(registration), context).ConfigureAwait(false);
    }

    internal static IReadOnlyList<MailTextProblem> Check(Type model, MarkdownMailText text)
    {
        IReadOnlyList<MailModelField> fields =
            [.. MailTemplateCatalog.FieldsOf(model), .. MailTemplateCatalog.ContextVariables];
        return
        [
            .. MailTextCheck.Of(text.Subject, isSubject: true, fields),
            .. MailTextCheck.Of(text.Body, isSubject: false, fields),
        ];
    }

    private MailTemplateRegistration Markdown(string mailType) =>
        _templates.Find(mailType) is { } registration && typeof(IMarkdownMail).IsAssignableFrom(registration.Type)
            ? registration
            : throw new InvalidOperationException($"'{mailType}' is not a registered Markdown mail.");
}
