using System.Text.Json;

namespace Moderato.Messaging;

/// <summary>
/// The wire format of message bodies: System.Text.Json web defaults (camelCase). Strongly typed values travel as raw values
/// through the <c>[JsonConverter]</c> generated on each type.
/// </summary>
internal sealed class MessageSerializer
{
    public MessageSerializer()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.MakeReadOnly(populateMissingResolver: true);
        Options = options;
    }

    public JsonSerializerOptions Options { get; }
}
