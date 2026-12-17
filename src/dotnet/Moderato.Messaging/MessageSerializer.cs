using System.Text.Json;

namespace Moderato.Messaging;

/// <summary>
/// The wire format of message bodies: System.Text.Json web defaults (camelCase) with required constructor parameters and
/// nullable annotations respected (an absent value object is poison, not <c>default</c>). Strongly typed values travel as raw
/// values through the <c>[JsonConverter]</c> generated on each type.
/// </summary>
// Mirrored by Moderato.Testing.Integration ModuleHost.WireFormat (DeliverAsync): change both together.
internal sealed class MessageSerializer
{
    public MessageSerializer()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true,
        };
        options.MakeReadOnly(populateMissingResolver: true);
        Options = options;
    }

    public JsonSerializerOptions Options { get; }
}
