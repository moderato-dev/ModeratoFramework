using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.AspNetCore.Endpoints;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Mail;
using Moderato.Mail.Messaging;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Mail.Api;
using Moderato.Modules.Mail.Application;
using Moderato.Modules.Mail.Infrastructure;
using Moderato.Modules.Mail.Infrastructure.Database;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Mail;

/// <summary>The central mail module (ADR-0070): receives the mails the modules queued through their outbox, sends
/// each with a job (retries, throttling), keeps the ones that failed for the admins and removes them after the period
/// of the app. Added by the host with <see cref="MailModuleHostApplicationBuilderExtensions.AddMailModule"/>.</summary>
public sealed class MailModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: schema, messaging, job names, route group.</summary>
    public const string ModuleName = MailTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;MailModule&gt;()</c> instead of
    /// <c>AddMailModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(MailModuleBuilder))?.ImplementationInstance as MailModuleBuilder
            ?? throw new InvalidOperationException(
                "The mail module needs its modules and database: add it with builder.AddMailModule(mail => "
                + "mail.UsedBy(...).UseSqlServerConnectionString(...)).");

        services.AddModeratoMail(configuration);
        services.AddDbContext<MailDbContext>(settings.Database!);
        services.TryAddScoped(
            provider => new FailedMails(
                provider.GetRequiredService<MailDbContext>(),
                provider.GetRequiredService<IJobScheduler>(),
                provider.GetRequiredService<TimeProvider>(),
                provider.GetService<ITenantContext>()));
        services.TryAddScoped<IFailedMails>(provider => provider.GetRequiredService<FailedMails>());
        services.TryAddScoped<IFailedMailStore>(provider => provider.GetRequiredService<FailedMails>());
        services.AddMessaging(ModuleName, m =>
        {
            foreach (var module in settings.Modules)
            {
                m.SubscribesAs<MailQueuedIntegrationEvent, ScheduleSendingMail>(
                    MailQueuedIntegrationEvent.MessageTypeOf(module));
            }

            m.UseEntityFrameworkOutbox<MailDbContext>();
        });
        services.AddJobs(ModuleName, jobs => jobs
            .AddJob<SendMailJob>(new JobRetryPolicy { MaxAttempts = 100 })
            .AddJob<CleanUpFailedMailsJob>()
            .AddRecurring(
                CleanUpFailedMailsJob.Name,
                new CleanUpFailedMailsArgs(),
                JobSchedule.Cron("41 3 * * *"),
                "Etc/UTC",
                RecurringScope.Host));
        services.AddPermissions([MailPermissions.ManageFailed]);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // Outside a tenant: the failed mails that belong to none.
        app = app.MapGroup("").AllowPlatformUser();
        app.Map<ListFailedMailsEndpoint>();
        app.Map<SendFailedMailAgainEndpoint>();
        app.Map<DeleteFailedMailEndpoint>();
    }
}
