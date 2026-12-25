using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>Registers a module's EF Core auditing: records to its outbox (ADR-0004) and the audit columns.</summary>
public static class EntityFrameworkAuditing
{
    /// <summary>The scope key of changes saved outside an audit scope; each such save gets its own scope ID.</summary>
    public const string UnscopedKey = "audit.unscoped";

    /// <summary>Audits the module's changes saved through <typeparamref name="TDbContext"/>: every change of a
    /// registered row goes to the module's outbox in the same <c>SaveChanges</c>, and the audit columns are stamped.
    /// Registers the module's keyed <see cref="IAuditRecorder"/>. The module also needs
    /// <c>UseEntityFrameworkOutbox</c>; levels and personal data: <c>AddAuditPolicy</c>.</summary>
    public static ModuleMessagingBuilder UseEntityFrameworkAuditing<TDbContext>(
        this ModuleMessagingBuilder builder,
        Action<AuditedEntitiesBuilder> configure)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var audited = new AuditedEntitiesBuilder();
        configure(audited);
        var entities = audited.Entities;
        var module = builder.Module;

        builder.PublishesAs<ModuleAuditRecorded<TDbContext>>(AuditRecordedIntegrationEvent.MessageTypeOf(module));
        builder.Services.AddModeratoAuditing();
        builder.Services.AddSingleton(new AuditedTypesOf<TDbContext>([.. entities.Keys]));
        builder.Services.AddKeyedScoped<IAuditRecordSink>(module, (provider, _) =>
            new OutboxAuditRecordSink<TDbContext>(provider.GetRequiredKeyedService<IOutbox>(module)));
        builder.Services.AddKeyedScoped<IAuditRecorder>(
            module,
            (provider, _) => new AuditRecorder<TDbContext>(module, provider));
        builder.Services.ConfigureDbContext<TDbContext>((provider, options) =>
            options.AddInterceptors(new AuditSaveChangesInterceptor(module, typeof(TDbContext), entities, provider)));
        return builder;
    }

    /// <summary>The types registered with <c>audit.Entity&lt;T&gt;(...)</c> for <typeparamref name="TDbContext"/>, for
    /// the convention test <c>EveryAggregateHasAuditConfiguration</c>. Empty without auditing.</summary>
    /// <param name="services">The app's services.</param>
    public static IReadOnlyCollection<Type> AuditedTypes<TDbContext>(IServiceProvider services)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        return [.. services.GetServices<AuditedTypesOf<TDbContext>>().SelectMany(audited => audited.Types)];
    }

    private sealed record AuditedTypesOf<TDbContext>(IReadOnlyList<Type> Types);
}
