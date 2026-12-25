using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Mcp;

// The JSON of the app's API, so a tool and an endpoint describe the same thing the same way.
internal sealed class McpJson
{
    private readonly Dictionary<Type, Type> _wireTypes;

    public McpJson(IOptions<JsonOptions> api, IEnumerable<IStronglyTypedValueCatalog> catalogs)
    {
        Options = new JsonSerializerOptions(api.Value.SerializerOptions)
        {
            // A number is a number: "string or number" in the schema only confuses the client.
            NumberHandling = JsonNumberHandling.Strict,
            // Read by an AI, not by a browser: é instead of \u00e9.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        Options.Converters.Insert(0, new ResultJsonConverter());
        Options.TypeInfoResolver ??= new DefaultJsonTypeInfoResolver();
        Options.MakeReadOnly();
        _wireTypes = WireTypes.From(catalogs);
        Schema = new AIJsonSchemaCreateOptions { TransformSchemaNode = DescribeStronglyTypedValue };
    }

    public JsonSerializerOptions Options { get; }

    public AIJsonSchemaCreateOptions Schema { get; }

    public JsonElement SchemaOf(Type type) =>
        AIJsonUtilities.CreateJsonSchema(type, serializerOptions: Options, inferenceOptions: Schema);

    // An AccountId is a string or number on the wire; its converter hides that from the schema.
    private JsonNode DescribeStronglyTypedValue(AIJsonSchemaCreateContext context, JsonNode schema)
    {
        var type = context.TypeInfo.Type;
        if (!_wireTypes.TryGetValue(Nullable.GetUnderlyingType(type) ?? type, out var wireType))
        {
            // A type with an own converter: anything goes. The SDK cannot read the short form of that, `true`.
            return schema is JsonObject ? schema : new JsonObject();
        }

        var described = JsonObject.Create(SchemaOf(wireType))!;
        described.Remove("$schema");
        if (Nullable.GetUnderlyingType(type) is not null)
            described["type"] = new JsonArray(described["type"]?.DeepClone(), "null");
        foreach (var (name, value) in schema as JsonObject ?? [])
            described[name] = value?.DeepClone();
        return described;
    }

    private sealed class WireTypes : IStronglyTypedValueVisitor
    {
        private readonly Dictionary<Type, Type> _types = [];

        public static Dictionary<Type, Type> From(IEnumerable<IStronglyTypedValueCatalog> catalogs)
        {
            var visitor = new WireTypes();
            foreach (var catalog in catalogs)
                catalog.Accept(visitor);
            return visitor._types;
        }

        public void VisitId<TId, TValue>(string? owner)
            where TId : struct, IId<TId, TValue>
            where TValue : notnull =>
            _types[typeof(TId)] = typeof(TValue);

        public void VisitValueObject<TValueObject, TValue>()
            where TValueObject : struct, IValueObject<TValueObject, TValue>
            where TValue : notnull =>
            _types[typeof(TValueObject)] = typeof(TValue);
    }
}
