namespace Moderato.Localization.Generators.Tests;

/// <summary>
/// A Banking.Domain.Shared project: errors (as in the dotnet-backend example) and its base-language file.
/// </summary>
internal static class Samples
{
    public const string EnglishPath = "/src/Banking.Domain.Shared/locales/en.json";

    public const string DutchPath = "/src/Banking.Domain.Shared/locales/nl.json";

    public const string Errors = """
        using Moderato.Results;

        namespace Banking.Accounts;

        public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");

        public sealed record InvalidAccountNameError(AccountNameProblem Reason) : DomainError("accounts.name-invalid");

        public enum AccountNameProblem
        {
            Empty,
            TooLong,
            InvalidCharacters,
        }
        """;

    public const string English = """
        {
          "accounts.max-reached": "At most {maximum, number} accounts; you have {actual, number}.",
          "@accounts.max-reached": { "description": "Too many accounts.", "placeholders": { "maximum": { "type": "int" } } },
          "accounts.name-invalid": "{reason, select, empty {Required.} tooLong {Too long.} other {Invalid.}}",
          "audit.accounts.opened": "Opened account {accountName}"
        }
        """;

    public const string Dutch = """
        {
          "accounts.max-reached": "Maximaal {maximum, number} rekeningen; u hebt er {actual, number}.",
          "accounts.name-invalid": "{reason, select, empty {Verplicht.} tooLong {Te lang.} other {Ongeldig.}}",
          "audit.accounts.opened": "Rekening {accountName} geopend"
        }
        """;

    public static GeneratorRun Run(string errors = Errors, string english = English, string dutch = Dutch) =>
        GeneratorHarness.Run([errors], [(EnglishPath, english), (DutchPath, dutch)]);
}
