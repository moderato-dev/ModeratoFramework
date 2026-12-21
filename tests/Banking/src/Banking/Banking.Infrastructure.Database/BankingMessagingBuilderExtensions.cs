using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;

namespace Banking.Infrastructure.Database;

public static class BankingMessagingBuilderExtensions
{
    // <snippet:use-banking-database>
    // outbox/inbox + auditing of the aggregates.
    public static ModuleMessagingBuilder UseBankingDatabase(this ModuleMessagingBuilder messaging) => messaging
        .UseEntityFrameworkOutbox<BankingDbContext>()
        .UseEntityFrameworkAuditing<BankingDbContext>(audit => audit
            .Entity<Customer>("customer", customer => customer.Id)
            .Entity<Account>("account", account => account.Id));
    // </snippet:use-banking-database>
}
