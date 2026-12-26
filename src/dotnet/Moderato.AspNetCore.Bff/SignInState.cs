using System.Text.Json.Serialization;

namespace Moderato.AspNetCore.Bff;

// What the sign-in page shows now, the answer to every request of the flow: the contract of @moderato-dev/account.
internal sealed record SignInState(string Step)
{
    public const string Identifier = "identifier";
    public const string Password = "password";
    public const string Done = "done";

    public bool HasLocalAccounts { get; init; }

    public bool HasPasskeys { get; init; }

    public IReadOnlyList<SignInMethod> Methods { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ContinueAs? ContinueAs { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UserName { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ForgotPasswordUrl { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Data { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Url { get; init; }
}

// DisplayName: null when the app gave the provider no name.
internal sealed record SignInMethod(string Name, string? DisplayName, string Url);

internal sealed record ContinueAs(string Name, string Url);

internal sealed record IdentifierRequest(string? UserName = null, string? ReturnUrl = null, string? Tenant = null);

internal sealed record PasswordRequest(string? Password = null);

internal sealed record PasskeyOptionsRequest(string? ReturnUrl = null, string? Tenant = null);

internal sealed record PasskeyRequest(string? Credential = null);
