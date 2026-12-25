using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;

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

internal sealed class NotificationMailOptionsValidator(
    IServiceProviderIsKeyedService services
) : IValidateOptions<NotificationMailOptions>
{
    private const string Setting = $"{NotificationMailOptions.SectionName}:{nameof(NotificationMailOptions.Module)}";

    public ValidateOptionsResult Validate(string? name, NotificationMailOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Module))
        {
            return ValidateOptionsResult.Fail(
                $"{Setting} is not set: the app chooses the module whose outbox queues notification mails.");
        }

        if (!services.IsKeyedService(typeof(IMail), options.Module))
        {
            return ValidateOptionsResult.Fail(
                $"{Setting} is '{options.Module}', but that module queues no mail: add m.UseMail<TModule>() to its "
                + "AddMessaging.");
        }

        return services.IsKeyedService(typeof(IOutboxUnitOfWork), options.Module)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{Setting} is '{options.Module}', but no {nameof(IOutboxUnitOfWork)} is registered for it, so its "
                + "mails would never be saved: add m.UseEntityFrameworkOutbox<TDbContext>(), or register one next to "
                + "your own outbox store.");
    }
}
