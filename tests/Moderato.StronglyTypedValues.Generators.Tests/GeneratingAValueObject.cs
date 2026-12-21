using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// <c>[ValueObject&lt;TValue&gt;] readonly partial record struct X;</c> plus the author's <c>Validate</c>: the
/// generator writes the private constructor, <c>Value</c>, <c>Create</c>, <c>TryCreate</c>, <c>From</c>, parsing,
/// <c>ToString</c>, the JSON converter and the catalog entry (ADR-0042, #27).
/// </summary>
public sealed class GeneratingAValueObject
{
    private const string Errors = """
        namespace Banking.Customers
        {
            public sealed record InvalidEmailAddressError() : Moderato.Results.InvalidError("customers.email-invalid");
            public sealed record EmailAddressTakenError() : Moderato.Results.StateConflictError("customers.email-taken");
        }
        """;

    [Theory]
    [InlineData("string", "value.Length > 0")]
    [InlineData("int", "value > 0")]
    [InlineData("long", "value > 0")]
    [InlineData("decimal", "value > 0m")]
    [InlineData("System.Guid", "value != System.Guid.Empty")]
    [InlineData("System.DateOnly", "value.Year > 1900")]
    public void Supported_underlying_type_compiles_without_warnings_or_errors(string valueType, string rule)
    {
        var run = Run($$"""
            [ValueObject<{{valueType}}>]
            public readonly partial record struct EmailAddress
            {
                private static InvalidEmailAddressError? Validate({{valueType}} value) => {{rule}} ? null : new InvalidEmailAddressError();
            }
            """);

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.Contains("Banking.Customers.EmailAddress.g.cs", run.HintNames);
    }

    [Fact]
    public void Value_object_implements_IValueObject_and_gets_its_members()
    {
        var run = Run(EmailAddress);

        var type = run.Compilation.GetTypeByMetadataName("Banking.Customers.EmailAddress")!;
        var interfaces = type.AllInterfaces.Select(item => item.ToDisplayString()).ToList();
        var members = type.GetMembers().Select(member => member.Name).ToHashSet();

        Assert.Contains(
            "Moderato.StronglyTypedValues.IValueObject<Banking.Customers.EmailAddress, string>",
            interfaces);
        Assert.Contains("System.ISpanParsable<Banking.Customers.EmailAddress>", interfaces);
        Assert.Superset(
            new HashSet<string> {
                "Value",
                "IsDefault",
                "Create",
                "TryCreate",
                "From",
                "Parse",
                "TryParse",
                "ToString"
            },
            members);
        Assert.All(
            type.InstanceConstructors.Where(constructor => constructor.Parameters.Length > 0),
            constructor => Assert.Equal(Accessibility.Private, constructor.DeclaredAccessibility));
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Create_returns_a_Result_with_the_specific_error()
    {
        var run = Run(EmailAddress);

        var create = (IMethodSymbol)run.Compilation.GetTypeByMetadataName("Banking.Customers.EmailAddress")!.GetMembers(
            "Create").Single();

        Assert.Equal(
            "Moderato.Results.Result<Banking.Customers.EmailAddress, Banking.Customers.InvalidEmailAddressError>",
            create.ReturnType.ToDisplayString());
    }

    [Fact]
    public void Value_is_get_only_so_with_cannot_bypass_Validate()
    {
        var run = Run(EmailAddress + """

            public static class Bypass
            {
                public static EmailAddress Try(EmailAddress email) => email with { Value = "x" };
            }
            """);

        Assert.Contains(run.CompilationProblems, problem => problem.Id is "CS0200" or "CS8852");
    }

    [Fact]
    public void Json_converter_validates_through_ValueObjectJsonConverter()
    {
        var run = Run(EmailAddress);

        var converter = run.Compilation.GetTypeByMetadataName("Banking.Customers.EmailAddressJsonConverter")!;

        Assert.Equal(
            "Moderato.StronglyTypedValues.Json.ValueObjectJsonConverter<Banking.Customers.EmailAddress, string>",
            converter.BaseType!.ToDisplayString());
    }

    [Fact]
    public void Members_the_author_writes_are_never_generated()
    {
        var run = Run("""
            [ValueObject<string>]
            public readonly partial record struct EmailAddress
            {
                private static InvalidEmailAddressError? Validate(string value) => value.Contains('@') ? null : new InvalidEmailAddressError();

                public override string ToString() => "<" + Value + ">";

                public static EmailAddress From(string value) => Create(value).Value;
            }
            """);

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.DoesNotContain(
            "public override string ToString()",
            run.Source("Banking.Customers.EmailAddress.g.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void An_author_overload_with_another_signature_does_not_suppress_the_generated_member()
    {
        var run = Run("""
            [ValueObject<string>]
            public readonly partial record struct EmailAddress
            {
                private static InvalidEmailAddressError? Validate(string value) => value.Contains('@') ? null : new InvalidEmailAddressError();

                public static EmailAddress Parse(string s) => Parse(s, null);

                public static EmailAddress Create(string user, string domain) => Create(user + "@" + domain).Value;
            }
            """);

        var type = run.Compilation.GetTypeByMetadataName("Banking.Customers.EmailAddress")!;

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.Equal(3, type.GetMembers("Parse").Length);
        Assert.Equal(2, type.GetMembers("Create").Length);
    }

    [Fact]
    public void MODVO008_Normalize_with_the_wrong_signature()
    {
        var run = Run("""
            [ValueObject<string>]
            public readonly partial record struct EmailAddress
            {
                private static InvalidEmailAddressError? Validate(string value) => null;

                private static string Normalize(string value, bool lower) => value;
            }
            """);

        var diagnostic = Assert.Single(run.GeneratorDiagnostics);
        Assert.Equal("MODVO008", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.DoesNotContain("Banking.Customers.EmailAddress.g.cs", run.HintNames);
    }

    [Fact]
    public void Catalog_visits_ids_and_value_objects_in_name_order()
    {
        var run = Run(EmailAddress + """

            [StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        var catalog = run.Source("Banking.Domain.Shared.BankingStronglyTypedValues.g.cs");
        var id = catalog.IndexOf(
            "visitor.VisitId<global::Banking.Customers.CustomerId, long>(null);",
            StringComparison.Ordinal);
        var valueObject = catalog.IndexOf(
            "visitor.VisitValueObject<global::Banking.Customers.EmailAddress, string>();",
            StringComparison.Ordinal);

        Assert.True(id >= 0 && valueObject > id, catalog);
    }

    [Theory]
    [InlineData(
        "public readonly record struct EmailAddress { private static InvalidEmailAddressError? Validate(string value) "
        + "=> null; }",
        "MODVO001")]
    [InlineData(
        "public partial record struct EmailAddress { private static InvalidEmailAddressError? Validate(string value) "
        + "=> null; }",
        "MODVO002")]
    [InlineData(
        "public readonly partial record struct EmailAddress(string Value) { private static InvalidEmailAddressError? "
        + "Validate(string value) => null; }",
        "MODVO004")]
    [InlineData(
        "public readonly partial record struct EmailAddress { public string Value { get; init; } private static "
        + "InvalidEmailAddressError? Validate(string value) => null; }",
        "MODVO004")]
    [InlineData(
        "public readonly partial record struct EmailAddress { public EmailAddress(int length) { } private static "
        + "InvalidEmailAddressError? Validate(string value) => null; }",
        "MODVO004")]
    [InlineData("public readonly partial record struct EmailAddress;", "MODVO006")]
    [InlineData(
        "public readonly partial record struct EmailAddress { private static string? Validate(string value) => null; }",
        "MODVO006")]
    public void Misuse_is_reported_and_nothing_is_generated(string declaration, string id)
    {
        var run = Run("[ValueObject<string>]\n" + declaration);

        var diagnostic = Assert.Single(run.GeneratorDiagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.DoesNotContain("Banking.Customers.EmailAddress.g.cs", run.HintNames);
    }

    [Fact]
    public void MODVO003_unsupported_underlying_type()
    {
        var run = Run("""
            [ValueObject<bool>]
            public readonly partial record struct Flag
            {
                private static InvalidEmailAddressError? Validate(bool value) => null;
            }
            """);

        Assert.Equal("MODVO003", Assert.Single(run.GeneratorDiagnostics).Id);
    }

    [Fact]
    public void MODVO005_nested_value_object()
    {
        var run = Run("""
            public static partial class Outer
            {
                [ValueObject<string>]
                public readonly partial record struct EmailAddress
                {
                    private static InvalidEmailAddressError? Validate(string value) => null;
                }
            }
            """);

        Assert.Contains(run.GeneratorDiagnostics, diagnostic => diagnostic.Id == "MODVO005");
    }

    [Fact]
    public void MODVO007_error_that_is_not_an_InvalidError_is_info_and_still_generated()
    {
        var run = Run("""
            [ValueObject<string>]
            public readonly partial record struct EmailAddress
            {
                private static EmailAddressTakenError? Validate(string value) => null;
            }
            """);

        var diagnostic = Assert.Single(run.GeneratorDiagnostics);
        Assert.Equal("MODVO007", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Info, diagnostic.Severity);
        Assert.Contains("Banking.Customers.EmailAddress.g.cs", run.HintNames);
        Assert.Empty(run.CompilationProblems);
    }

    private const string EmailAddress = """
        [ValueObject<string>]
        public readonly partial record struct EmailAddress
        {
            private static InvalidEmailAddressError? Validate(string value) => value.Contains('@') ? null : new InvalidEmailAddressError();

            private static string Normalize(string value) => value.Trim().ToLowerInvariant();
        }
        """;

    private static GeneratorRun Run(string source) =>
        GeneratorHarness.Run(
            [Errors, "using Moderato.StronglyTypedValues;\n\nnamespace Banking.Customers;\n\n" + source]);
}
