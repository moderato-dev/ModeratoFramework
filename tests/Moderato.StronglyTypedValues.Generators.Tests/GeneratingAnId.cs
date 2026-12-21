namespace Moderato.StronglyTypedValues.Generators.Tests;

public sealed class GeneratingAnId
{
    [Theory]
    [InlineData("", "int")]
    [InlineData("", "long")]
    [InlineData("(GuidKind.V4)", "System.Guid")]
    [InlineData("(GuidKind.V7)", "System.Guid")]
    [InlineData("(GuidKind.SqlServerSequential)", "System.Guid")]
    [InlineData("", "string")]
    public void Supported_underlying_type_compiles_without_warnings_or_errors(string arguments, string valueType)
    {
        var run = GeneratorHarness.Run($$"""
            using Moderato.StronglyTypedValues;

            namespace Banking.Customers;

            [StronglyTypedId{{arguments}}]
            public readonly partial record struct CustomerId({{valueType}} Value);
            """);

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.Contains("Banking.Customers.CustomerId.g.cs", run.HintNames);
    }

    [Fact]
    public void Id_implements_IId_with_its_own_type_and_the_underlying_type()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        var id = run.Compilation.GetTypeByMetadataName("Banking.Customers.CustomerId")!;
        var implemented = id.AllInterfaces.Select(type => type.ToDisplayString()).ToList();

        Assert.Contains("Moderato.StronglyTypedValues.IId<Banking.Customers.CustomerId, long>", implemented);
        Assert.Contains("System.IParsable<Banking.Customers.CustomerId>", implemented);
        Assert.Contains("System.ISpanParsable<Banking.Customers.CustomerId>", implemented);
    }

    [Fact]
    public void Id_gets_From_Parse_TryParse_and_ToString_members()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        var id = run.Compilation.GetTypeByMetadataName("Banking.Customers.CustomerId")!;
        var members = id.GetMembers().Select(member => member.Name).ToHashSet();

        Assert.Superset(new HashSet<string> { "From", "Parse", "TryParse", "ToString" }, members);
    }

    [Theory]
    [InlineData("V4", "New()")]
    [InlineData("V7", "New(global::System.TimeProvider time)")]
    [InlineData("SqlServerSequential", "New(global::System.TimeProvider time)")]
    public void Guid_id_gets_New_for_its_kind(string kind, string signature)
    {
        var run = GeneratorHarness.Run($$"""
            namespace Banking.Accounts;

            [Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.{{kind}})]
            public readonly partial record struct AccountId(System.Guid Value);
            """);

        Assert.Empty(run.CompilationProblems);
        Assert.Contains(
            $"public static global::Banking.Accounts.AccountId {signature}",
            run.Source("Banking.Accounts.AccountId.g.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Author_written_New_replaces_the_generated_one()
    {
        var run = GeneratorHarness.Run("""
            using System;
            using Moderato.StronglyTypedValues;

            namespace Banking.Accounts;

            [StronglyTypedId(GuidKind.V7)]
            public readonly partial record struct AccountId(Guid Value)
            {
                public static AccountId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));
            }
            """);

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.DoesNotContain(" New(", run.Source("Banking.Accounts.AccountId.g.cs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(
        "V7",
        "public static AccountId New(string seed) => new(Guid.Parse(seed));",
        "New(global::System.TimeProvider time)")]
    [InlineData(
        "V4",
        "public static AccountId New(TimeProvider time) => new(Guid.CreateVersion7(time.GetUtcNow()));",
        "New()")]
    [InlineData("V7", "public static AccountId New() => new(Guid.NewGuid());", "New(global::System.TimeProvider time)")]
    public void Author_written_New_with_another_signature_does_not_replace_the_generated_one(
        string kind,
        string authorNew,
        string generated)
    {
        var run = GeneratorHarness.Run($$"""
            using System;
            using Moderato.StronglyTypedValues;

            namespace Banking.Accounts;

            [StronglyTypedId(GuidKind.{{kind}})]
            public readonly partial record struct AccountId(Guid Value)
            {
                {{authorNew}}
            }
            """);

        Assert.Empty(run.CompilationProblems);
        Assert.Contains(
            $"public static global::Banking.Accounts.AccountId {generated}",
            run.Source("Banking.Accounts.AccountId.g.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Id_that_does_not_wrap_a_guid_gets_no_New()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        Assert.DoesNotContain(" New(", run.Source("Banking.Customers.CustomerId.g.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Id_in_the_global_namespace_compiles()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct OrderId(int Value);
            """);

        Assert.Empty(run.CompilationProblems);
        Assert.Contains("OrderId.g.cs", run.HintNames);
    }

    [Fact]
    public void Internal_id_compiles_with_a_public_catalog()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            internal readonly partial record struct CustomerId(long Value);
            """);

        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Generated_source_is_marked_auto_generated_and_nullable_enabled()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(string Value);
            """);

        var source = run.Source("Banking.Customers.CustomerId.g.cs");

        Assert.StartsWith("// <auto-generated/>", source, StringComparison.Ordinal);
        Assert.Contains("#nullable enable", source, StringComparison.Ordinal);
    }
}
