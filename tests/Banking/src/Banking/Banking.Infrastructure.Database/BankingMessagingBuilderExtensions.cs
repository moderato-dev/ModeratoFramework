using Banking.Domain.Accounts;
using Banking.Domain.Customers;
using Banking.Domain.SafeDepositBoxes;
using Banking.Domain.Transfers;
using Moderato.Auditing.EntityFrameworkCore;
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
            // <snippet-hide> Account, Transfer: the same
            .Entity<Account>("account", account => account.Id)
            .Entity<Transfer>("transfer", transfer => transfer.Id)
            // </snippet-hide>
            .Entity<SafeDepositBox>("safe-deposit-box", box => box.Id));
    // </snippet:use-banking-database>
}
