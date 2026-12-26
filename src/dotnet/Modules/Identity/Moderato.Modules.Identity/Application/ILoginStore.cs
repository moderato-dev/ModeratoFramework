using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal interface ILoginStore
{
    // Never the last way to sign in.
    Task<Result<SaveLoginError>> RemoveAsync(Guid userId, string loginId, CancellationToken cancellationToken);

    // Two different users.
    Task<Result<SaveMergeError>> MergeAsync(Guid survivingId, Guid mergedId, CancellationToken cancellationToken);
}

// A feature that tells the person; saved together with the login.
internal interface ILoginNotice
{
    Task StageAsync(Guid userId, string name, string email, UserLoginInfo login);
}

internal static class LoginId
{
    private const int Length = 32;

    // The key of a login is what the provider calls the person: it stays on the server.
    public static string Of(string provider, string key) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{provider}\n{key}")))[..Length];
}
