using System.Text.Json;

namespace Moderato.Jobs;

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
