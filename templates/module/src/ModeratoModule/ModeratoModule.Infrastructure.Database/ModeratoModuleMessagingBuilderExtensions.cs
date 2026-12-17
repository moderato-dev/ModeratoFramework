using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace ModeratoModule.Infrastructure.Database;

/// <summary>The database side of the module's messaging: the rows stay internal to this project.</summary>
public static class ModeratoModuleMessagingBuilderExtensions
{
    /// <summary>
    /// Outbox and inbox in <see cref="ModeratoModuleDbContext"/> (committed with the use case), and auditing of the aggregate rows:
    /// add <c>.Entity&lt;CustomerRow&gt;("customer", row =&gt; row.Id)</c> per audited aggregate.
    /// </summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UseModeratoModuleDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<ModeratoModuleDbContext>()
        .UseEntityFrameworkAuditing<ModeratoModuleDbContext>(_ => { });
}
