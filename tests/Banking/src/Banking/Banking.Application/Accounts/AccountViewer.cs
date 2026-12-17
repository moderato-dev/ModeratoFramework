namespace Banking.Application.Accounts;

/// <summary>
/// Who reads an account: staff with <c>banking.accounts.read</c> see every account of the tenant; an online banking user
/// with only <c>banking.accounts.read-own</c> sees the accounts of the customer they log in as. The API decides from the
/// permissions; another holder's account answers 404, like an account that does not exist.
/// </summary>
public sealed record AccountViewer
{
    private AccountViewer(string? holderUserId) => HolderUserId = holderUserId;

    /// <summary>Staff: every account.</summary>
    public static AccountViewer Staff { get; } = new(holderUserId: null);

    /// <summary>The user ID that must be the holder's online banking login; <see langword="null"/> for staff.</summary>
    public string? HolderUserId { get; }

    /// <summary>An online banking user: only their own accounts.</summary>
    /// <param name="userId">The user ID (<c>sub</c>/<c>oid</c>).</param>
    /// <returns>The viewer.</returns>
    public static AccountViewer Holder(string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return new(userId);
    }
}
