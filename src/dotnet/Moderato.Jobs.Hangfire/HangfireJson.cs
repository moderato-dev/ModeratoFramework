using System.Text.Json.Serialization;

namespace Moderato.Jobs.Hangfire;

/// <summary>The JSON the adapter writes itself: the captured context of a job, as one string argument.</summary>
[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
internal sealed partial class HangfireJson : JsonSerializerContext;
