using Catalog.Infrastructure.Database.Halls;
using Catalog.Infrastructure.Database.Performances;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Catalog.Infrastructure.Database;

/// <summary>The database side of the module's messaging: the rows stay internal to this project.</summary>
public static class CatalogMessagingBuilderExtensions
{
    /// <summary>Outbox and inbox in <see cref="CatalogDbContext"/> (committed with the use case), and auditing of the hall and performance rows.</summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UseCatalogDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<CatalogDbContext>()
        .UseEntityFrameworkAuditing<CatalogDbContext>(audit => audit
            .Entity<HallRow>("hall", row => row.Id)
            .Entity<PerformanceRow>("performance", row => row.Id));
}
