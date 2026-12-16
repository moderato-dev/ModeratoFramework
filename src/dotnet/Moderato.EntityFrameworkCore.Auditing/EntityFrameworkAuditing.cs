using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Modules.Audit.Contracts;

namespace Moderato.EntityFrameworkCore.Auditing;

/// <summary>Registers a module's EF Core auditing: records to its outbox (ADR-0004) and the audit columns.</summary>
public static class EntityFrameworkAuditing
{
    /// <summary>The scope key of changes saved outside an audit scope; each such save gets its own scope ID.</summary>
    public const string UnscopedKey = "audit.unscoped";

    /// <summary>
    /// Audits the module's changes saved through <typeparamref name="TDbContext"/>: every change of a registered row becomes an
    /// <see cref="AuditRecord"/> in the module's outbox (same <c>SaveChanges</c>), published as
    /// <c>&lt;module&gt;.audit-recorded.v1</c> (<see cref="AuditRecordedIntegrationEvent"/>); the audit columns
    /// (<see cref="AuditColumns.HasAuditColumns{TRow}"/>) are stamped on every insert and update. Registers the keyed scoped
    /// <see cref="IAuditRecordSink"/> and calls <c>AddModeratoAuditing()</c>. Levels and personal-data fields: <c>AddAuditPolicy</c>.
    /// The module also needs an outbox store (<c>m.UseEntityFrameworkOutbox&lt;TDbContext&gt;()</c>).
    /// </summary>
    /// <typeparam name="TDbContext">The module's DbContext, registered with <c>AddDbContext</c> (not pooled).</typeparam>
    /// <param name="builder">The module's messaging builder.</param>
    /// <param name="configure">Which rows are audited as which entity type.</param>
    /// <returns>The same builder.</returns>
    public static ModuleMessagingBuilder UseEntityFrameworkAuditing<TDbContext>(this ModuleMessagingBuilder builder, Action<AuditedEntitiesBuilder> configure)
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
        builder.Services.AddKeyedScoped<IAuditRecordSink>(module, (provider, _) =>
            new OutboxAuditRecordSink<TDbContext>(provider.GetRequiredKeyedService<IOutbox>(module)));
        builder.Services.ConfigureDbContext<TDbContext>((provider, options) =>
            options.AddInterceptors(new AuditSaveChangesInterceptor(module, typeof(TDbContext), entities, provider)));
        return builder;
    }
}
