using System.Text.Json;

namespace Moderato.Jobs;

/// <summary>
/// Reads and writes job arguments: web defaults with required constructor parameters and nullable annotations respected
/// (strongly typed values carry their own <c>[JsonConverter]</c>), then the host's changes.
/// </summary>
internal sealed class JobSerializer
{
    private readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public JobSerializer(IEnumerable<Action<JsonSerializerOptions>> configure)
    {
        foreach (var change in configure)
        {
            change(_options);
        }
    }

    public string Serialize<T>(T value) => JsonSerializer.Serialize(value, _options);

    public T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, _options) ?? throw new JsonException("The job arguments are null.");
}
