using System.Text.Json.Serialization;

namespace Moderato.Jobs.Hangfire;

[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
internal sealed partial class HangfireJson : JsonSerializerContext;
