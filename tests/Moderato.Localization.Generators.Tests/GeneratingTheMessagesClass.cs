namespace Moderato.Localization.Generators.Tests;

public sealed class GeneratingTheMessagesClass
{
    [Fact]
    public void Assembly_without_errors_or_locale_files_gets_nothing()
    {
        var run = GeneratorHarness.Run("namespace Banking; public sealed record Customer(string Name);");

        Assert.Empty(run.HintNames);
        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void Json_files_outside_a_locales_folder_are_not_locale_files()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            ("/src/Banking/appsettings.json", "{}"),
            ("/src/Banking/config/en.json", "{}"));

        Assert.Empty(run.HintNames);
    }

    [Fact]
    public void One_class_per_assembly_named_after_the_module()
    {
        var run = Samples.Run();

        Assert.Equal(["Banking.Domain.Shared.BankingMessages.g.cs"], run.HintNames);
        Assert.Contains("namespace Banking.Domain.Shared;", run.Source, StringComparison.Ordinal);
        Assert.Contains("public static partial class BankingMessages", run.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Valid_errors_and_files_report_nothing()
    {
        var run = Samples.Run();

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void Key_constants_for_every_base_language_key()
    {
        var source = Samples.Run().Source;

        Assert.Contains(
            "public const string AccountsMaxReached = \"accounts.max-reached\";",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "public const string AccountsNameInvalid = \"accounts.name-invalid\";",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "public const string AuditAccountsOpened = \"audit.accounts.opened\";",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "/// <summary><c>accounts.max-reached</c>: At most {maximum, number} accounts; "
            + "you have {actual, number}.</summary>",
            source,
            StringComparison.Ordinal);
        Assert.DoesNotContain("@accounts", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Key_constant_names_stay_unique_and_valid()
    {
        var run = GeneratorHarness.Run(
            "namespace Banking;",
            (Samples.EnglishPath, """{ "a.b-c": "1", "a-b.c": "2", "1st.place": "3", "keys": "4", "x.class": "5" }"""));

        Assert.Contains("ABC_2 = \"a.b-c\"", run.Source, StringComparison.Ordinal);
        Assert.Contains("ABC = \"a-b.c\"", run.Source, StringComparison.Ordinal);
        Assert.Contains("_1stPlace = \"1st.place\"", run.Source, StringComparison.Ordinal);
        Assert.Contains("Keys_ = \"keys\"", run.Source, StringComparison.Ordinal);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Parameter_reader_maps_each_error_to_its_camel_cased_properties()
    {
        var source = Samples.Run().Source;

        Assert.Contains("global::Banking.Accounts.MaxAccountsReachedError e =>", source, StringComparison.Ordinal);
        Assert.Contains("[\"actual\"] = e.Actual,", source, StringComparison.Ordinal);
        Assert.Contains("[\"maximum\"] = e.Maximum,", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Enum_parameters_become_camel_case_select_keys_without_reflection()
    {
        var source = Samples.Run().Source;

        Assert.Contains("[\"reason\"] = SelectKey(e.Reason),", source, StringComparison.Ordinal);
        Assert.Contains(
            "global::Banking.Accounts.AccountNameProblem.TooLong => \"tooLong\",",
            source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Code_passed_through_an_abstract_error_is_found()
    {
        var run = GeneratorHarness.Run(
            """
            using Moderato.Results;
            namespace Banking;
            public abstract record NotFoundError(string Code, string Entity) : DomainError(Code);
            public sealed record CustomerNotFoundError(long CustomerId) : NotFoundError("customers.not-found", "customer");
            """,
            (Samples.EnglishPath, """{ "customers.not-found": "No {entity} {customerId, number}." }"""));

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Contains("[\"customerId\"] = e.CustomerId,", run.Source, StringComparison.Ordinal);
        Assert.Contains("[\"entity\"] = e.Entity,", run.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("global::Banking.NotFoundError e", run.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Error_without_parameters_gets_an_empty_dictionary()
    {
        var run = GeneratorHarness.Run(
            "public sealed record CustomerBlockedError() : "
            + "Moderato.Results.DomainError(\"accounts.customer-blocked\");",
            (Samples.EnglishPath, """{ "accounts.customer-blocked": "This customer is blocked." }"""));

        Assert.Contains("global::CustomerBlockedError => NoParameters,", run.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Inaccessible_and_generic_errors_are_left_out_of_the_reader()
    {
        var run = GeneratorHarness.Run(
            """
            using Moderato.Results;
            public static class Holder
            {
                private sealed record HiddenError() : DomainError("hidden.error");
            }
            public sealed record GenericError<T>(T Value) : DomainError("generic.error");
            """,
            (Samples.EnglishPath, """{ "hidden.error": "Hidden.", "generic.error": "Generic {value}." }"""));

        Assert.DoesNotContain("global::Holder.HiddenError", run.Source, StringComparison.Ordinal);
        Assert.DoesNotContain("global::GenericError", run.Source, StringComparison.Ordinal);
        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Generated_code_compiles_without_warnings()
    {
        var run = GeneratorHarness.Run(
            [
                Samples.Errors,
                """
                using Moderato.Results;
                namespace Banking.Customers;
                public sealed record CustomerBlockedError() : DomainError("accounts.customer-blocked");
                public sealed record PlaceError(int? Place, AccountKind? Kind, string? Note) : DomainError("customers.place");
                public enum AccountKind { Savings, Current }
                internal sealed record InternalError(int Count) : DomainError("customers.internal");
                public static class Outer { public sealed record NestedError(int Count) : DomainError("customers.nested"); }
                """,
            ],
            [(Samples.EnglishPath, Samples.English.Replace(
                "\"audit.accounts.opened\"",
                "\"accounts.customer-blocked\": \"Blocked & <done>.\", "
                + "\"customers.place\": \"{place, number} {kind} {note}\", "
                + "\"customers.internal\": \"{count, number}\", \"customers.nested\": \"{count, number}\", "
                + "\"audit.accounts.opened\"",
                StringComparison.Ordinal))]);

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.StartsWith("// <auto-generated/>", run.Source, StringComparison.Ordinal);
    }

    [Fact]
    public void Locale_files_without_Moderato_Results_get_keys_only()
    {
        var compilation = GeneratorHarness.CreateCompilation(["namespace Banking;"], isReferencingResults: false);
        var driver = GeneratorHarness.CreateDriver([GeneratorHarness.Text(Samples.EnglishPath, """{ "a.b": "x" }""")])
            .RunGeneratorsAndUpdateCompilation(
                compilation,
                out var output,
                out _,
                TestContext.Current.CancellationToken);
        var run = new GeneratorRun(driver, output);

        Assert.DoesNotContain("GetParameters", run.Source, StringComparison.Ordinal);
        Assert.Contains("public const string AB = \"a.b\";", run.Source, StringComparison.Ordinal);
        Assert.Empty(run.CompilationProblems);
    }
}
