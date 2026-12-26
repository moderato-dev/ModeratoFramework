using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Moderato.Modules.Identity.TwoFactor;

// What the pages of the two steps send and get, and what the sign-in remembers for them.
internal static class StepJson
{
    public static StepAnswer Read(JsonElement input)
    {
        try
        {
            return input.Deserialize<StepAnswer>(JsonSerializerOptions.Web) ?? new StepAnswer();
        }
        catch (JsonException)
        {
            return new StepAnswer();
        }
    }

    public static T? Read<T>(string? state)
        where T : class => state is null ? null : JsonSerializer.Deserialize<T>(state);

    public static string Write<T>(T state) => JsonSerializer.Serialize(state);

    public static bool AreEqual(string typed, string expected) => CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(typed.Trim()),
        Encoding.UTF8.GetBytes(expected));
}

internal sealed record StepAnswer(
    string? Action = null,
    string? Code = null,
    string? Credential = null,
    string? Name = null
);

internal sealed record SecondStepQuestion
{
    public required bool HasAuthenticator { get; init; }

    public required bool HasPasskey { get; init; }

    public required bool HasRecoveryCodes { get; init; }

    public required bool HasMailReset { get; init; }

    public required bool HasPhoneReset { get; init; }

    public string? CodeSentBy { get; init; }

    public string? PasskeyOptions { get; init; }
}

internal sealed record SetUpQuestion
{
    public required bool CanAddPasskey { get; init; }

    public string? Key { get; init; }

    public string? Uri { get; init; }

    public string? PasskeyOptions { get; init; }

    public bool IsSetUp { get; init; }

    public IReadOnlyList<string>? RecoveryCodes { get; init; }
}
