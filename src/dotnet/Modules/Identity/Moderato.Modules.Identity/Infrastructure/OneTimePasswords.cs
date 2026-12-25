using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class OneTimePasswords(
    UserManager<IdentityModuleUser> users,
    IOptions<IdentityOptions> options
) : IOneTimePasswords
{
    // Without characters that look alike: somebody reads the password out or types it over.
    private const string Lower = "abcdefghijkmnpqrstuvwxyz";
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Digits = "23456789";
    private const int Length = 16;
    private const int GroupLength = 4;

    public async Task<Result<string, SaveUserError>> SetAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
            return (SaveUserError)new UserNotFoundError(userId);

        // Saved together with the password. A user locked out by wrong passwords can sign in again.
        user.HasOneTimePassword = true;
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var password = Create(options.Value.Password);
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, password);
        if (result.Succeeded)
            return password;

        if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure)))
            return (SaveUserError)new ConcurrencyConflictError();

        throw new InvalidOperationException(
            "The app refuses its own one-time password: "
            + string.Join(", ", result.Errors.Select(error => error.Code)) + ".");
    }

    // Groups of four with a dash between them: the dash is the character that is no letter or digit.
    internal static string Create(PasswordOptions rules)
    {
        var length = Math.Max(Length, Math.Max(rules.RequiredLength, rules.RequiredUniqueChars * 2));
        string text;
        do
        {
            text = string.Join(
                '-',
                RandomNumberGenerator.GetItems<char>(Lower + Upper + Digits, length)
                    .Chunk(GroupLength)
                    .Select(group => new string(group)));
        }
        while (!text.Any(Lower.Contains) || !text.Any(Upper.Contains) || !text.Any(Digits.Contains)
            || text.Distinct().Count() < rules.RequiredUniqueChars);

        return text;
    }
}
