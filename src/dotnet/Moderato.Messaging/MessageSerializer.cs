using System.Text.Json;
using Moderato.Ids;
using Moderato.Ids.Json;

namespace Moderato.Messaging;

/// <summary>
/// The wire format of message bodies: System.Text.Json web defaults (camelCase) plus a converter for every ID of every
/// <see cref="IIdCatalog"/> registered in DI, so IDs travel as raw values.
/// </summary>
internal sealed class MessageSerializer
{
    public MessageSerializer(IEnumerable<IIdCatalog> catalogs)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        foreach (var catalog in catalogs)
        {
            options.Converters.AddStronglyTypedIds(catalog);
        }

        options.MakeReadOnly(populateMissingResolver: true);
        Options = options;
    }

    public JsonSerializerOptions Options { get; }
}
