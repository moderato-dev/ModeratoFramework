namespace Moderato.StronglyTypedValues.Generators.Tests;

/// <summary>
/// Every strongly typed value carries <c>[JsonConverter]</c> naming a generated closed converter, so every serializer
/// uses it without registration (ADR-0042). An author's own <c>[JsonConverter]</c> wins.
/// </summary>
public sealed class NamingTheJsonConverter
{
    [Fact]
    public void Id_gets_a_JsonConverter_attribute_naming_its_generated_converter()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        var id = run.Compilation.GetTypeByMetadataName("Banking.Customers.CustomerId")!;
        var attribute = id.GetAttributes().Single(
            attribute => attribute.AttributeClass?.Name == "JsonConverterAttribute");
        var converter = run.Compilation.GetTypeByMetadataName("Banking.Customers.CustomerIdJsonConverter")!;

        Assert.Equal(converter, attribute.ConstructorArguments[0].Value);
        Assert.Equal(
            "Moderato.StronglyTypedValues.Json.StronglyTypedValueJsonConverter<Banking.Customers.CustomerId, long>",
            converter.BaseType!.ToDisplayString());
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Internal_id_gets_an_internal_converter()
    {
        var run = GeneratorHarness.Run("""
            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            internal readonly partial record struct CustomerId(long Value);
            """);

        var converter = run.Compilation.GetTypeByMetadataName("Banking.Customers.CustomerIdJsonConverter")!;

        Assert.Equal(Microsoft.CodeAnalysis.Accessibility.Internal, converter.DeclaredAccessibility);
        Assert.Empty(run.CompilationProblems);
    }

    [Fact]
    public void Author_JsonConverter_is_kept_and_none_is_generated()
    {
        var run = GeneratorHarness.Run("""
            using System.Text.Json;
            using System.Text.Json.Serialization;

            namespace Banking.Customers;

            [Moderato.StronglyTypedValues.StronglyTypedId]
            [JsonConverter(typeof(OwnConverter))]
            public readonly partial record struct CustomerId(long Value);

            public sealed class OwnConverter : JsonConverter<CustomerId>
            {
                public override CustomerId Read(ref Utf8JsonReader reader, System.Type typeToConvert, JsonSerializerOptions options) => new(reader.GetInt64());

                public override void Write(Utf8JsonWriter writer, CustomerId value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Value);
            }
            """);

        Assert.Null(run.Compilation.GetTypeByMetadataName("Banking.Customers.CustomerIdJsonConverter"));
        Assert.Empty(run.CompilationProblems);
    }
}
