using System.Text.RegularExpressions;

namespace Moderato.Messaging;

/// <summary>
/// The rule for a wire name: <c>&lt;module&gt;.&lt;kebab-name&gt;[.&lt;kebab-name&gt;].v&lt;n&gt;</c>, e.g.
/// <c>payments.payment-succeeded.v1</c>. Stable across renames of the CLR type; a breaking change of the body is a new
/// version.
/// </summary>
public static partial class MessageTypeName
{
    /// <summary>The pattern a wire name matches.</summary>
    public const string Pattern = @"^[a-z][a-zA-Z0-9]*(\.[a-z0-9]+(-[a-z0-9]+)*)+\.v[1-9][0-9]*$";

    /// <summary>Checks a wire name.</summary>
    /// <param name="messageType">The name to check.</param>
    /// <returns><see langword="true"/> when it matches <see cref="Pattern"/>.</returns>
    public static bool IsValid(string? messageType) => messageType is not null && PatternRegex().IsMatch(messageType);

    internal static void ThrowIfInvalid(string? messageType, Type eventType)
    {
        if (!IsValid(messageType))
        {
            throw new ArgumentException(
                $"{eventType.Name}.MessageType '{messageType}' is not a message type: use <module>.<kebab-name>.v<n> "
                + "(payments.payment-succeeded.v1).");
        }
    }

    // \z instead of $: $ also matches before a trailing newline.
    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*(\.[a-z0-9]+(-[a-z0-9]+)*)+\.v[1-9][0-9]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
