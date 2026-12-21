using Banking.Domain.Shared.Customers;

namespace Banking.Domain.Customers;

/// <summary>
/// The external sanctions screening (Banking.Infrastructure.Sanctions). The bank may not register a listed person.
/// </summary>
public interface ISanctionsScreening
{
    /// <summary>Asks whether a sanctions list holds <paramref name="name"/>.</summary>
    /// <param name="name">The name to screen.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns><see langword="true"/> when the name is listed.</returns>
    /// <remarks>Unavailable: the call throws and the registration fails (500); the screening is never
    /// skipped.</remarks>
    Task<bool> IsListedAsync(CustomerName name, CancellationToken cancellationToken);
}
