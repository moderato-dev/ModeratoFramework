namespace ModeratoModule.Domain.Shared;

/// <summary>The module's names, shared by every layer: one place, no string literals.</summary>
public static class ModeratoModuleNames
{
    /// <summary>
    /// The module name (<c>IModule.Name</c>, also the route prefix): keys the outbox, idempotency store, jobs, audit
    /// policy and messages.
    /// </summary>
    public const string Module = "moderato-module";

    /// <summary>The module's SQL schema (camelCase).</summary>
    public const string Schema = "moderatoModule";

    /// <summary>The connection string name of the module's database (falls back to <c>Default</c>).</summary>
    public const string ConnectionStringName = "ModeratoModule";
}
