namespace Moderato.Jobs.Abstractions;

/// <summary>Where a recurring job runs.</summary>
public enum RecurringScope
{
    /// <summary>Once per occurrence, in host scope (no tenant).</summary>
    Host,

    /// <summary>
    /// Once per occurrence per tenant of <c>ITenantCatalog</c> (read at every occurrence, so new tenants are picked
    /// up), each as its own job with that tenant restored: a failing tenant is retried on its own and never blocks the
    /// others.
    /// </summary>
    PerTenant,
}
