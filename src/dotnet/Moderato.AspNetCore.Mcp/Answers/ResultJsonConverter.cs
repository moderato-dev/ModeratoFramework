using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using Moderato.Results;

namespace Moderato.AspNetCore.Mcp;

// Writes the value of a result; an error is thrown to AnswerErrors.
internal sealed class ResultJsonConverter : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType
        && typeToConvert.GetGenericTypeDefinition() is var definition
        && (definition == typeof(Result<,>) || definition == typeof(Result<>));

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var arguments = typeToConvert.GetGenericArguments();
        var converter = arguments.Length == 2 ? typeof(OfValue<,>) : typeof(OfNothing<>);
        return (JsonConverter)Activator.CreateInstance(converter.MakeGenericType(arguments))!;
    }

    [SuppressMessage("Performance", "CA1812", Justification = "Created by CreateConverter.")]
    private sealed class OfValue<T, TError> : JsonConverter<Result<T, TError>>
        where T : notnull
        where TError : notnull
    {
        public override Result<T, TError> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, Result<T, TError> value, JsonSerializerOptions options)
        {
            if (value.IsFailure)
                throw UseCaseFailedException.For(value.Error);

            JsonSerializer.Serialize(writer, value.Value, options);
        }
    }

    [SuppressMessage("Performance", "CA1812", Justification = "Created by CreateConverter.")]
    private sealed class OfNothing<TError> : JsonConverter<Result<TError>>
        where TError : notnull
    {
        public override Result<TError> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, Result<TError> value, JsonSerializerOptions options)
        {
            if (value.IsFailure)
                throw UseCaseFailedException.For(value.Error);

            JsonSerializer.Serialize(writer, new Done(), options);
        }
    }
}

// The answer of a use case without a value.
internal sealed record Done
{
    public bool IsDone { get; init; } = true;
}
