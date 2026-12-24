using System.Security.Cryptography;
using System.Text;

namespace Moderato.Jobs.Hangfire;

// Hangfire keys hold at most 100 characters: deduplication keys (up to ~300) are hashed.
internal static class HangfireStorageKeys
{
    public const string RecurringSet = "moderato:recurring";

    public const string RecurringLock = "moderato:recurring:lock";

    public const int MaxRecurringIdLength = 100 - 19;

    public const string JobIdField = "JobId";

    public const string KeyField = "Key";

    private const string RecurringPrefix = "moderato:recurring:";

    // A recurring ID contains a dot, so it is never "lock".
    public static string Recurring(string id) => RecurringPrefix + id;

    public static string Deduplication(string key) =>
        "moderato:dedup:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    public static string? JobIdOf(Dictionary<string, string>? hash) => hash?.GetValueOrDefault(JobIdField);

    public static double Score(DateTimeOffset instant) => instant.ToUnixTimeMilliseconds() / 1000d;
}
