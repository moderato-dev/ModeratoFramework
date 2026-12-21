namespace Banking.Domain.Shared;

// <snippet:banking-names>
// one place for the module names, no string literals; Module keys the outbox, idempotency store, jobs, audit and
// messages.
/// <summary>The module's names, shared by every layer: one place, no string literals.</summary>
public static class BankingNames
{
    /// <summary>
    /// The module name (<c>IModule.Name</c>): keys the outbox, idempotency store, jobs, audit policy and messages.
    /// </summary>
    public const string Module = "banking";

    /// <summary>The module's SQL schema (camelCase).</summary>
    public const string Schema = "banking";

    /// <summary>The connection string name of the module's database.</summary>
    public const string ConnectionStringName = "Banking";
}
// </snippet:banking-names>
