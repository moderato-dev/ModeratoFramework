namespace Moderato.AspNetCore.Bff;

/// <summary>Where the BFF reads a signed-in Windows account again, every
/// <see cref="BffSessionSettings.RecheckInterval"/>. On a Windows host <c>AddModeratoBffWindowsSignIn()</c> registers
/// Active Directory (or the local accounts); register an own one before it.</summary>
public interface IWindowsDirectory
{
    /// <summary>Finds an account; an exception means that the directory gave no answer: the session goes on.</summary>
    /// <param name="sid">The security identifier (SID) of the account.</param>
    /// <param name="accountName">Its name at the sign-in: <c>CONTOSO\alice</c>.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The account, or <see langword="null"/> when it does not exist any more.</returns>
    Task<WindowsAccount?> FindAsync(string sid, string accountName, CancellationToken ct);
}

/// <summary>A Windows account as the directory knows it now.</summary>
/// <param name="IsEnabled">Whether it may sign in: not disabled and not expired. An account locked by wrong passwords
/// is enabled, else anybody could sign a user out.</param>
/// <param name="GroupSids">The SIDs of its security groups, nested ones included.</param>
public sealed record WindowsAccount(bool IsEnabled, IReadOnlyList<string> GroupSids);
