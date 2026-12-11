namespace Moderato.Testing.Integration.TestApp;

/// <summary>Names and values the tests and the app agree on.</summary>
public static class TestAppSettings
{
    public const string ConnectionStringName = "Main";
    public const string ReadAccounts = "accounts.read";
    public const string PartnerClient = "partner";
    public const int CurrentVersion = 1;
    public const string CurrentETag = "\"1\"";

    public static IReadOnlyList<string> Customers { get; } = ["Ann", "Bob", "Cid", "Dee", "Eve"];
}
