using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Catalog.Infrastructure.Database;

/// <summary>The database side of the module's messaging.</summary>
public static class CatalogMessagingBuilderExtensions
{
    /// <summary>
    /// Outbox and inbox in <see cref="CatalogDbContext"/> (committed with the use case), and auditing of the halls and
    /// performances.
    /// </summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UseCatalogDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<CatalogDbContext>()
        .UseEntityFrameworkAuditing<CatalogDbContext>(audit => audit
            .Entity<Hall>("hall", aggregate => aggregate.Id)
            .Entity<Performance>("performance", aggregate => aggregate.Id));
}
