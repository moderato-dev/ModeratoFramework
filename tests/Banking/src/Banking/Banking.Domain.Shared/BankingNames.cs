namespace Banking.Domain.Shared;

// <snippet:banking-names>
// one place for the module names, no string literals; Module keys the outbox, idempotency store, jobs, audit and
// messages.
public static class BankingNames
{
    public const string Module = "banking";
    public const string Schema = "banking";
    public const string ConnectionStringName = "Banking";
    public const string DefaultConnectionStringName = "Default";
}
// </snippet:banking-names>
