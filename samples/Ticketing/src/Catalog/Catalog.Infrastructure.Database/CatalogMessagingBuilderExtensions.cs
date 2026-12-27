using Catalog.Domain.Halls;
using Catalog.Domain.Performances;
using Catalog.Domain.Shared.Venues;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Catalog.Infrastructure.Database;

public static class CatalogMessagingBuilderExtensions
{
    public static ModuleMessagingBuilder UseCatalogDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<CatalogDbContext>()
        .UseEntityFrameworkAuditing<CatalogDbContext>(audit => audit
            .Entity<Hall>("hall", aggregate => aggregate.Id)
            .Entity<Performance>("performance", aggregate => aggregate.Id)
            .Entity<Venue>("venue", aggregate => aggregate.Id));
}
