using Moderato.Modules.Identity.Domain;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal interface IOwnAccountStore
{
    Task<OwnAccount?> FindAsync(Guid userId, CancellationToken cancellationToken);

    // Saves the name and the profile of the account that FindAsync gave.
    Task<Result<ConcurrencyConflictError>> SaveAsync(
        OwnAccount account,
        string name,
        CancellationToken cancellationToken);
}

internal sealed record OwnAccount(UserProfile Profile, string Name)
{
    public bool IsNameFromProvider { get; init; }

    public string? Email { get; init; }

    public bool IsEmailVerified { get; init; }

    public bool IsEmailFromProvider { get; init; }

    public bool HasPassword { get; init; }
}
