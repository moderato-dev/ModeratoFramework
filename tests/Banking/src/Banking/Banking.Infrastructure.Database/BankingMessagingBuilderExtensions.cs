using Banking.Infrastructure.Database.Accounts;
using Banking.Infrastructure.Database.Customers;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Banking.Infrastructure.Database;

/// <summary>The database side of the module's messaging: the rows stay internal to this project.</summary>
public static class BankingMessagingBuilderExtensions
{
    // <snippet:use-banking-database>
    // outbox/inbox + auditing of the aggregate rows.
    /// <summary>
    /// Outbox and inbox in <see cref="BankingDbContext"/> (committed with the use case), and auditing of the aggregate rows
    /// under the entity types <c>customer</c> and <c>account</c>.
    /// </summary>
    /// <param name="messaging">The module's messaging builder.</param>
    /// <returns>The same builder, for chaining.</returns>
    public static ModuleMessagingBuilder UseBankingDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<BankingDbContext>()
        .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit
            .Entity<CustomerRow>("customer", row => row.Id)
            .Entity<AccountRow>("account", row => row.Id));
    // </snippet:use-banking-database>
}
