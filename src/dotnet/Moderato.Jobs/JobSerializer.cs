using System.Text.Json;
using Moderato.Ids;
using Moderato.Ids.Json;

namespace Moderato.Jobs;

/// <summary>Reads and writes job arguments: web defaults, a converter per registered ID, then the host's changes.</summary>
internal sealed class JobSerializer
{
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    public JobSerializer(IEnumerable<IIdCatalog> catalogs, IEnumerable<Action<JsonSerializerOptions>> configure)
    {
        foreach (var catalog in catalogs)
        {
            _options.Converters.AddStronglyTypedIds(catalog);
        }

        foreach (var change in configure)
        {
            change(_options);
        }
    }

    public string Serialize<T>(T value) => JsonSerializer.Serialize(value, _options);

    public T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, _options) ?? throw new JsonException("The job arguments are null.");
}
