using System.Security.Claims;

namespace Moderato.Context;

/// <summary>The names of work without a user (ADR-0068): what the audit shows instead of an anonymous "system". Set one
/// with <see cref="CurrentUserAccessor.RunAsSystem"/>; jobs and message handlers have theirs already.</summary>
public static class SystemActors
{
    /// <summary>The longest name; the columns that store who did it are as long.</summary>
    public const int MaxLength = 128;

    /// <summary>The app's Migrator: what a migration writes in <c>CreatedBy</c> and <c>ChangedBy</c>.</summary>
    public const string Migrator = "system:migrator";

    /// <summary>A job: <c>system:job:reservations.expire-hold</c>.</summary>
    /// <param name="jobName">The registered job name.</param>
    public static string Job(string jobName) => Name("system:job:", jobName);

    /// <summary>The handler of a message: <c>system:handler:reservations.payments.payment-succeeded.v1</c>.</summary>
    /// <param name="subscription">The name of the subscription.</param>
    public static string Handler(string subscription) => Name("system:handler:", subscription);

    /// <summary>Another system that calls the app: <c>integration:github</c>.</summary>
    /// <param name="name">The system, in kebab-case.</param>
    public static string Integration(string name) => Name("integration:", name);

    /// <summary>The system actor <paramref name="principal"/> stands for; <see langword="null"/> for a user or
    /// nobody.</summary>
    /// <param name="principal">The principal, usually <see cref="ICurrentUser.Principal"/>.</param>
    public static string? Find(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);
        return CurrentUserPrincipal.FindSystemActor(principal);
    }

    private static string Name(string prefix, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var full = prefix + name;
        return full.Length <= MaxLength ? full : full[..MaxLength];
    }
}
