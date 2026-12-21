using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// An ID another module or system assigns names its owner: <c>[StronglyTypedId(Owner = "reservations")]</c>. It gets no
/// <c>New</c>, needs no <c>GuidKind</c> and the catalog passes the owner on (ADR-0043).
/// </summary>
public sealed class NamingTheOwner
{
    [Theory]
    [InlineData("System.Guid")]
    [InlineData("long")]
    [InlineData("string")]
    public void Owned_id_compiles_without_New(string valueType)
    {
        var run = GeneratorHarness.Run($$"""
            namespace Payments.Payments;

            [Moderato.StronglyTypedValues.StronglyTypedId(Owner = "reservations")]
            public readonly partial record struct OrderId({{valueType}} Value);
            """);

        var id = run.Compilation.GetTypeByMetadataName("Payments.Payments.OrderId")!;

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(run.CompilationProblems);
        Assert.Empty(id.GetMembers("New"));
        Assert.Single(id.GetMembers("From"));
    }

    [Fact]
    public void Catalog_passes_the_owner_to_the_visitor()
    {
        var run = GeneratorHarness.Run("""
            namespace Payments.Payments;

            [Moderato.StronglyTypedValues.StronglyTypedId(Owner = "reservations")]
            public readonly partial record struct OrderId(System.Guid Value);

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct PaymentNumber(long Value);
            """, "Payments.Domain.Shared");

        var catalog = run.Source("Payments.Domain.Shared.PaymentsStronglyTypedValues.g.cs");

        Assert.Contains(
            "visitor.VisitId<global::Payments.Payments.OrderId, global::System.Guid>(\"reservations\");",
            catalog,
            StringComparison.Ordinal);
        Assert.Contains(
            "visitor.VisitId<global::Payments.Payments.PaymentNumber, long>(null);",
            catalog,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"  \"")]
    public void MODID009_empty_owner(string owner)
    {
        var run = GeneratorHarness.Run($$"""
            [Moderato.StronglyTypedValues.StronglyTypedId(Owner = {{owner}})]
            public readonly partial record struct OrderId(long Value);
            """);

        Assert.Equal("MODID009", Assert.Single(run.GeneratorDiagnostics).Id);
        Assert.Empty(run.HintNames);
    }

    [Fact]
    public void MODID008_any_GuidKind_argument_with_an_owner_also_an_undefined_one()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId((Moderato.StronglyTypedValues.GuidKind)0, Owner = "reservations")]
            public readonly partial record struct OrderId(System.Guid Value);
            """);

        Assert.Equal("MODID008", Assert.Single(run.GeneratorDiagnostics).Id);
    }

    [Fact]
    public void MODID008_owned_id_with_a_GuidKind()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.V7, Owner = "reservations")]
            public readonly partial record struct OrderId(System.Guid Value);
            """);

        var diagnostic = Assert.Single(run.GeneratorDiagnostics);
        Assert.Equal("MODID008", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Empty(run.HintNames);
    }
}
