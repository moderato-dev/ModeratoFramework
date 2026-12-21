using System.Security.Cryptography;
using System.Text;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// The adapter's own entries in Hangfire storage (sets, hashes, distributed locks), next to Hangfire's. Hangfire keys
/// hold at most 100 characters: deduplication keys (up to ~300) are hashed.
/// </summary>
internal static class HangfireStorageKeys
{
    /// <summary>Sorted set of recurring IDs, score = next occurrence (Unix seconds).</summary>
    public const string RecurringSet = "moderato:recurring";

    /// <summary>Distributed lock of every change to the recurring jobs, including triggering occurrences.</summary>
    public const string RecurringLock = "moderato:recurring:lock";

    /// <summary>The longest recurring ID that fits a Hangfire key.</summary>
    public const int MaxRecurringIdLength = 100 - 19;

    public const string JobIdField = "JobId";

    public const string KeyField = "Key";

    private const string RecurringPrefix = "moderato:recurring:";

    /// <summary>
    /// The hash of one recurring job: its definition and next occurrence. IDs contain a dot, so never "lock".
    /// </summary>
    public static string Recurring(string id) => RecurringPrefix + id;

    /// <summary>
    /// The hash of one deduplication key: the pending job with it. Also the name of its distributed lock.
    /// </summary>
    public static string Deduplication(string key) =>
        "moderato:dedup:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public static string? JobIdOf(Dictionary<string, string>? hash) => hash?.GetValueOrDefault(JobIdField);

    public static double Score(DateTimeOffset instant) => instant.ToUnixTimeMilliseconds() / 1000d;
}
