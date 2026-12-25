using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Auditing.Abstractions;
using Moderato.Localization;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Mail.Messaging;

/// <summary>Lets a module queue mail through its outbox.</summary>
public static class MailMessaging
{
    /// <summary>The module queues mails: its keyed <see cref="IMail"/> stages them in its outbox. The mail module
    /// lists it in <c>UsedBy</c>.</summary>
    /// <typeparam name="TModule">The module class: tells the module's event type from that of others.</typeparam>
    /// <param name="builder">The module's messaging.</param>
    /// <returns>The builder.</returns>
    public static ModuleMessagingBuilder UseMail<TModule>(this ModuleMessagingBuilder builder)
        where TModule : class
    {
        ArgumentNullException.ThrowIfNull(builder);
        var module = builder.Module;
        // Two features of one module can both send mail.
        if (builder.Services.Any(d => d.ServiceType == typeof(UsesMail<TModule>)))
            return builder;

        builder.Services.AddSingleton(new UsesMail<TModule>());
        builder.PublishesAs<ModuleMailQueued<TModule>>(MailQueuedIntegrationEvent.MessageTypeOf(module));
        builder.Services.AddDataProtection();
        builder.Services.Configure<ModeratoLocalizationOptions>(
            options => options.AddFrameworkResources(typeof(MailMessaging).Assembly));
        builder.Services.TryAddSingleton<IMailVault, DataProtectionMailVault>();
        builder.Services.AddKeyedScoped<IMail>(module, (provider, _) =>
        {
            var queue = new OutboxMailQueue<TModule>(
                provider.GetRequiredKeyedService<IOutbox>(module),
                provider.GetRequiredService<IMailVault>(),
                provider.GetRequiredService<MailTemplates>(),
                provider.GetKeyedService<IAuditRecorder>(module));
            return new OutboxMail(
                queue,
                provider.GetRequiredService<TimeProvider>(),
                provider.GetService<ITenantContext>());
        });
        return builder;
    }

    private sealed class UsesMail<TModule>;

    private sealed class OutboxMail(
        IMailStager queue,
        TimeProvider time,
        ITenantContext? tenant
    ) : IMail
    {
        public MailBuilder To(MailRecipient recipient) => new(queue, time, tenant?.TenantId?.Value, recipient);
    }
}
