using Microsoft.Extensions.Options;

namespace Moderato.Notifications.Mail;

/// <summary>Settings of the mail channel, section <c>Moderato:Notifications:Mail</c>.</summary>
public sealed class NotificationMailOptions
{
    /// <summary>The section name.</summary>
    public const string SectionName = "Moderato:Notifications:Mail";

    /// <summary>The module whose outbox queues the mails (its keyed <c>IMail</c>, see <c>UseMail</c>);
    /// required.</summary>
    public string? Module { get; set; }
}

internal sealed class NotificationMailOptionsValidator : IValidateOptions<NotificationMailOptions>
{
    public ValidateOptionsResult Validate(string? name, NotificationMailOptions options) =>
        string.IsNullOrWhiteSpace(options.Module)
            ? ValidateOptionsResult.Fail(
                $"{NotificationMailOptions.SectionName}:{nameof(options.Module)} is not set: the app chooses the "
                + "module whose outbox queues notification mails.")
            : ValidateOptionsResult.Success;
}
