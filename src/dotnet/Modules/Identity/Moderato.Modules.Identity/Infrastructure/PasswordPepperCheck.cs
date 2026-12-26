using Moderato.Modules.Identity.Infrastructure.Database;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.Modules.Identity.Infrastructure;

[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class PasswordHashingOptionsValidator(
    IServiceProviderIsService services
) : IValidateOptions<PasswordHashingOptions>
{
    public ValidateOptionsResult Validate(string? name, PasswordHashingOptions options)
    {
        var failures = options.Failures(isPepperRequired: services.IsService(typeof(LocalSignIn))).ToList();
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}

// A pepper that is gone would answer "wrong password" to everybody who still has it: the host does not start.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class PasswordPepperCheck(
    IServiceScopeFactory scopes,
    IServiceProviderIsService services,
    IOptions<PasswordHashingOptions> options,
    ILogger<PasswordPepperCheck> logger
) : IHostedService
{
    private const string None = "none";

    private const string UsersPerPepper = $"""
        SELECT [Pepper], COUNT(*) AS [Users]
        FROM (
            SELECT CASE WHEN [PasswordHash] LIKE N'$%keyid=%$%$%'
                THEN SUBSTRING([PasswordHash], CHARINDEX(N'keyid=', [PasswordHash]) + 6,
                    CHARINDEX(N'$', [PasswordHash], CHARINDEX(N'keyid=', [PasswordHash]))
                        - CHARINDEX(N'keyid=', [PasswordHash]) - 6)
                ELSE N'{None}' END AS [Pepper]
            FROM [{IdentityModuleTables.Schema}].[AspNetUsers]
            WHERE [PasswordHash] IS NOT NULL) AS [Hashes]
        GROUP BY [Pepper]
        """;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // The build starts the host only to write the OpenAPI document.
        if (!services.IsService(typeof(LocalSignIn))
            || Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider")
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        // An app with a hasher of its own has no pepper of ours.
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<IdentityModuleUser>>();
        if (hasher is not PepperedPasswordHasher)
            return;

        foreach (var (pepper, users) in await CountAsync(scope.ServiceProvider, cancellationToken))
        {
            LogUsers(logger, pepper, users);
            if (pepper != None
                && !options.Value.Peppers.ContainsKey(pepper)
                && !options.Value.RetiredPeppers.Contains(pepper, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"{PasswordHashes.UnknownPepper(pepper)} Users: {users}.");
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // A database that is not there yet stops no host: the check of a password then names the missing pepper.
    private async Task<List<PepperUsers>> CountAsync(IServiceProvider provider, CancellationToken ct)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(Timeout);
        try
        {
            return await provider.GetRequiredService<IdentityModuleDbContext>().Database
                .SqlQueryRaw<PepperUsers>(UsersPerPepper)
                .ToListAsync(limited.Token);
        }
        catch (Exception exception) when (!ct.IsCancellationRequested
            && exception is DbException or OperationCanceledException or InvalidOperationException)
        {
            LogNotChecked(logger, exception);
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stored passwords with pepper {Pepper}: {Users} users")]
    private static partial void LogUsers(ILogger logger, string pepper, int users);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The peppers of the stored passwords could not be checked: the identity database does not answer")]
    private static partial void LogNotChecked(ILogger logger, Exception exception);

    private sealed record PepperUsers(string Pepper, int Users);
}
