using Moderato.Ids;

namespace Banking.Domain.Shared.Accounts;

// <snippet:account-id>
// Guid v7: needed before the insert (Location, event, idempotent replay).
/// <summary>
/// An account's ID: a version 7 <see cref="Guid"/>, because the ID is needed before the insert (the <c>Location</c> of the
/// 201, the <c>AccountOpened</c> event, the idempotent replay).
/// </summary>
[StronglyTypedId]
public readonly partial record struct AccountId(Guid Value)
{
    /// <summary>A new, time-ordered ID.</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The ID.</returns>
    public static AccountId New(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new(Guid.CreateVersion7(time.GetUtcNow()));
    }
}
// </snippet:account-id>
