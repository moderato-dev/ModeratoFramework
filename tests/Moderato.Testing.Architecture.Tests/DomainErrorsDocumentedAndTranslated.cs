using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class DomainErrorsDocumentedAndTranslated : IDisposable
{
    private readonly Sample _sample = new();
    private readonly System.Reflection.Assembly _shared;

    public DomainErrorsDocumentedAndTranslated() =>
        _shared = _sample.Add("Banking.Domain.Shared", """
            using Moderato.Results;
            namespace Banking
            {
                public sealed record MaxAccountsReachedError(int Actual, int Maximum) : DomainError("accounts.max-reached");
                public sealed record CustomerBlockedError(long CustomerId, string Reason, System.Guid Trace) : DomainError("accounts.customer-blocked");
                public abstract record AccountError() : DomainError("accounts.base");
            }
            """);

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Errors_whose_code_is_in_the_documentation_conform() =>
        ModuleConventions.For(module => module.DomainShared(_shared))
            .DomainErrorsAreDocumented(["accounts.max-reached", "accounts.customer-blocked"]);

    [Fact]
    public void Every_error_missing_from_the_documentation_is_listed_with_its_code()
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.DomainShared(_shared)).DomainErrorsAreDocumented(
                ["accounts.max-reached"]));

        Assert.Contains("CustomerBlockedError", message, StringComparison.Ordinal);
        Assert.Contains("accounts.customer-blocked", message, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxAccountsReachedError", message, StringComparison.Ordinal);
        Assert.DoesNotContain("AccountError", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Errors_translated_in_every_locale_conform() =>
        ModuleConventions.For(module => module.DomainShared(_shared)).DomainErrorsAreTranslated(
            new Dictionary<string, string[]>
            {
                ["en"] = ["accounts.max-reached", "accounts.customer-blocked", "customers.not-found"],
                ["nl"] = ["accounts.max-reached", "accounts.customer-blocked"],
            });

    [Fact]
    public void Every_error_missing_in_a_locale_is_listed_with_that_locale()
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.DomainShared(_shared)).DomainErrorsAreTranslated(
                new Dictionary<string, string[]>
                {
                    ["en"] = ["accounts.max-reached", "accounts.customer-blocked"],
                    ["nl"] = ["accounts.max-reached"],
                }));

        Assert.Contains("nl", message, StringComparison.Ordinal);
        Assert.Contains("accounts.customer-blocked", message, StringComparison.Ordinal);
        Assert.DoesNotContain("en:", message, StringComparison.Ordinal);
    }

    [Fact]
    public void No_locales_at_all_is_a_failure_not_a_pass() =>
        Violations.Of(
            () => ModuleConventions.For(module => module.DomainShared(_shared)).DomainErrorsAreTranslated(
                new Dictionary<string, string[]>()));
}
