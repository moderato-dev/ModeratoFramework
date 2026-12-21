using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>
/// Service Bus name limits and the one shortening rule for names beyond them. Stable forever: shortened names live in
/// Azure (Bicep) and in emulator configs, so the rule never changes.
/// </summary>
public static class ServiceBusNames
{
    /// <summary>The longest topic name Service Bus accepts.</summary>
    public const int MaxTopicNameLength = 260;

    /// <summary>The longest subscription name Service Bus accepts.</summary>
    public const int MaxSubscriptionNameLength = 50;

    /// <summary>The longest session ID Service Bus accepts.</summary>
    public const int MaxSessionIdLength = 128;

    private const int HashLength = 8;

    /// <summary>
    /// Returns <paramref name="name"/> when it fits <paramref name="maxLength"/>; otherwise its beginning (without
    /// trailing <c>.</c>, <c>-</c>, <c>_</c>) + <c>-</c> + the first 8 hex digits of the SHA-256 of the full name. Same
    /// input, same output, everywhere.
    /// </summary>
    /// <param name="name">The full name.</param>
    /// <param name="maxLength">The limit (at least 10).</param>
    /// <returns>A name of at most <paramref name="maxLength"/> characters.</returns>
    public static string Fit(string name, int maxLength)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, HashLength + 2);
        if (name.Length <= maxLength)
        {
            return name;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(name));
        var suffix = Convert.ToHexStringLower(hash, 0, HashLength / 2);
        var prefix = name[..(maxLength - HashLength - 1)].TrimEnd('.', '-', '_');
        return string.Create(CultureInfo.InvariantCulture, $"{prefix}-{suffix}");
    }
}
