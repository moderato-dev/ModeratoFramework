using Moderato.Mail.Templates;
using Moderato.Results;

namespace Moderato.Modules.MailTemplates.Application;

internal sealed record MailTextNotFoundError(string MailType, string Language)
    : NotFoundError("mail-templates.not-found");

internal sealed record MailTextNotEditableError(string MailType) : RuleViolationError("mail-templates.not-editable");

internal sealed record NoOwnMailAddressError() : RuleViolationError("mail-templates.no-own-address");

internal sealed record InvalidMailTextError(MailTextProblem Problem) : InvalidError(CodeOf(Problem.Kind))
{
    private static string CodeOf(MailTextProblemKind kind) => kind switch
    {
        MailTextProblemKind.Empty => "mail-templates.text-empty",
        MailTextProblemKind.UnknownField => "mail-templates.text-unknown-field",
        MailTextProblemKind.NotAllowed => "mail-templates.text-not-allowed",
        MailTextProblemKind.Html => "mail-templates.text-html",
        MailTextProblemKind.TooLong => "mail-templates.text-too-long",
        MailTextProblemKind.Link => "mail-templates.text-link",
        _ => "mail-templates.text-syntax",
    };
}

internal union TryMailTextError(
    MailTextNotFoundError,
    InvalidMailTextError);

internal union SendTestMailError(
    MailTextNotFoundError,
    InvalidMailTextError,
    NoOwnMailAddressError)
{
    public static implicit operator SendTestMailError(TryMailTextError error) => error switch
    {
        MailTextNotFoundError e => e,
        InvalidMailTextError e => e,
    };
}

internal union ChangeMailTextError(
    MailTextNotFoundError,
    MailTextNotEditableError,
    InvalidMailTextError,
    StaleVersionError,
    ConcurrencyConflictError)
{
    public static implicit operator ChangeMailTextError(TryMailTextError error) => error switch
    {
        MailTextNotFoundError e => e,
        InvalidMailTextError e => e,
    };
}

// The parameters of the texts in locales/*.json.
internal static class MailTemplatesErrorMessages
{
    public static IReadOnlyDictionary<string, object?>? GetParameters(DomainError error) => error switch
    {
        InvalidMailTextError e => new Dictionary<string, object?>(StringComparer.Ordinal) { ["name"] = e.Problem.Name },
        _ => null,
    };
}
