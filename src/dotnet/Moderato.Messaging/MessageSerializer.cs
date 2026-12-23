using System.Text.Json;

namespace Moderato.Messaging;

// Nullable annotations respected: an absent value object is poison, not default.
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
