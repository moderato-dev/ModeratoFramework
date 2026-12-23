using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;

namespace Moderato.Messaging.AzureServiceBus;

/// <summary>A topic: one per publishing module; publishers send every message of the module to it.</summary>
/// <param name="Name">The Service Bus name (the module name, shortened only beyond
/// <see cref="ServiceBusNames.MaxTopicNameLength"/>).</param>
/// <param name="Module">The publishing module.</param>
public sealed record ServiceBusTopicDefinition(string Name, string Module);

/// <summary>
/// A subscription: one per consuming module and message type, with a <c>$Default</c> rule that takes only that type.
/// </summary>
/// <param name="Topic">The topic: the module prefix of <paramref name="MessageType"/>.</param>
/// <param name="Name">The Service Bus name: <paramref name="Subscription"/>, shortened beyond
/// <see cref="ServiceBusNames.MaxSubscriptionNameLength"/>.</param>
/// <param name="Subscription">The registry name <c>&lt;module&gt;.&lt;messageType&gt;</c>, given to
/// <see cref="IMessagePump"/>.</param>
/// <param name="Module">The consuming module.</param>
/// <param name="MessageType">The wire name the rule filters on (correlation filter on <c>Subject</c>).</param>
public sealed record ServiceBusSubscriptionDefinition(
    string Topic,
    string Name,
    string Subscription,
    string Module,
    string MessageType
);

/// <summary>
/// The Service Bus entities a registry needs, computed without I/O: the single source for Bicep input
/// (<see cref="ToJson"/>), the emulator (<see cref="ToEmulatorConfig"/>), opt-in provisioning and the convention test
/// (<see cref="FindDifferences"/>). Entities are listed in ordinal name order, so the output does not depend on
/// registration order.
/// </summary>
public sealed class ServiceBusTopology
{
    /// <summary>
    /// The name of the rule on every subscription; replacing <c>$Default</c> removes the catch-all filter ARM would
    /// add.
    /// </summary>
    public const string RuleName = "$Default";

    /// <summary>The one namespace name the emulator accepts.</summary>
    public const string EmulatorNamespace = "sbemulatorns";

    // Keys of the emulator config (constants: CA1507 mistakes them for member names).
    private const string EmulatorTopics = "Topics";
    private const string EmulatorSubscriptions = "Subscriptions";

    private static readonly TimeSpan EmulatorMaxTimeToLive = TimeSpan.FromHours(1);
    private static readonly TimeSpan EmulatorMaxDuplicateDetectionWindow = TimeSpan.FromMinutes(5);
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    private readonly Dictionary<string, ServiceBusSubscriptionDefinition> _bySubscription;

    private ServiceBusTopology(
        IReadOnlyList<ServiceBusTopicDefinition> topics,
        IReadOnlyList<ServiceBusSubscriptionDefinition> subscriptions,
        ServiceBusTopologySettings settings)
    {
        Topics = topics;
        Subscriptions = subscriptions;
        Settings = settings;
        _bySubscription = subscriptions.ToDictionary(subscription => subscription.Subscription, StringComparer.Ordinal);
    }

    /// <summary>The topics, by name.</summary>
    public IReadOnlyList<ServiceBusTopicDefinition> Topics { get; }

    /// <summary>The subscriptions, by topic and name.</summary>
    public IReadOnlyList<ServiceBusSubscriptionDefinition> Subscriptions { get; }

    /// <summary>The entity settings.</summary>
    public ServiceBusTopologySettings Settings { get; }

    /// <summary>
    /// Computes the topology: a topic per module that publishes or whose messages are subscribed to (the module prefix
    /// of the wire name), a subscription per registry subscription.
    /// </summary>
    /// <param name="registry">The host's messaging registry.</param>
    /// <param name="settings">The entity settings.</param>
    /// <returns>The topology.</returns>
    /// <exception cref="InvalidOperationException">Two names collide (Service Bus names ignore case).</exception>
    public static ServiceBusTopology FromRegistry(IMessagingRegistry registry, ServiceBusTopologySettings settings)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(settings);

        var topics = registry.Publications.Select(publication => publication.Module)
            .Concat(registry.Subscriptions.Select(subscription => ModuleOf(subscription.MessageType)))
            .Distinct(StringComparer.Ordinal)
            .Select(module => new ServiceBusTopicDefinition(TopicName(module), module))
            .OrderBy(topic => topic.Name, StringComparer.Ordinal)
            .ToList();
        var subscriptions = registry.Subscriptions
            .Select(subscription => new ServiceBusSubscriptionDefinition(
                TopicName(ModuleOf(subscription.MessageType)),
                ServiceBusNames.Fit(subscription.Name, ServiceBusNames.MaxSubscriptionNameLength),
                subscription.Name,
                subscription.Module,
                subscription.MessageType))
            .OrderBy(subscription => subscription.Topic, StringComparer.Ordinal)
            .ThenBy(subscription => subscription.Name, StringComparer.Ordinal)
            .ToList();

        ThrowIfColliding(topics.Select(topic => (topic.Name, topic.Module)), "Topic");
        ThrowIfColliding(
            subscriptions.Select(
                subscription => ($"{subscription.Topic}/{subscription.Name}", subscription.Subscription)),
            "Subscription");
        return new ServiceBusTopology(topics, subscriptions, settings);
    }

    /// <summary>
    /// The topic a message of <paramref name="messageType"/> is sent to: the one of its module prefix.
    /// </summary>
    /// <param name="messageType">The wire name.</param>
    /// <returns>The topic name.</returns>
    public static string TopicFor(string messageType)
    {
        ArgumentException.ThrowIfNullOrEmpty(messageType);
        return TopicName(ModuleOf(messageType));
    }

    /// <summary>
    /// The subscription with registry name <paramref name="subscription"/>; <see langword="null"/> when there is none.
    /// </summary>
    /// <param name="subscription">The registry name.</param>
    /// <returns>The subscription.</returns>
    public ServiceBusSubscriptionDefinition? FindSubscription(string subscription) =>
        _bySubscription.GetValueOrDefault(subscription);

    /// <summary>
    /// The topology as JSON for Bicep (<c>loadJsonContent</c>): <c>topics[]</c> and <c>subscriptions[]</c>, each with
    /// <c>properties</c>
    /// in ARM names (passed through as is) and a <c>rule</c>; <c>module</c>, <c>messageType</c>, <c>subscription</c>
    /// are for people and tests.
    /// </summary>
    /// <returns>Indented JSON.</returns>
    public string ToJson() => ToJsonNode().ToJsonString(Indented);

    /// <summary>
    /// The emulator's <c>Config.json</c> (mounted at <c>/ServiceBus_Emulator/ConfigFiles/Config.json</c>): the same
    /// entities in the preset namespace <see cref="EmulatorNamespace"/>, capped at the emulator's limits (time to live
    /// 1 h, duplicate detection 5 min), console logging.
    /// </summary>
    /// <returns>Indented JSON.</returns>
    public string ToEmulatorConfig()
    {
        var timeToLive = Duration(Min(Settings.MessageTimeToLive, EmulatorMaxTimeToLive));
        var topics = new JsonArray();
        foreach (var topic in Topics)
        {
            var subscriptions = new JsonArray();
            foreach (var subscription in Subscriptions.Where(subscription => subscription.Topic == topic.Name))
            {
                subscriptions.Add(new JsonObject
                {
                    ["Name"] = subscription.Name,
                    ["Properties"] = new JsonObject
                    {
                        ["DeadLetteringOnMessageExpiration"] = true,
                        ["DefaultMessageTimeToLive"] = timeToLive,
                        ["LockDuration"] = Duration(Settings.LockDuration),
                        ["MaxDeliveryCount"] = Settings.MaxDeliveryCount,
                        ["ForwardDeadLetteredMessagesTo"] = string.Empty,
                        ["ForwardTo"] = string.Empty,
                        ["RequiresSession"] = true,
                    },
                    ["Rules"] = new JsonArray(new JsonObject
                    {
                        ["Name"] = RuleName,
                        ["Properties"] = new JsonObject
                        {
                            ["FilterType"] = "Correlation",
                            ["CorrelationFilter"] = new JsonObject { ["Label"] = subscription.MessageType },
                        },
                    }),
                });
            }

            topics.Add(new JsonObject
            {
                ["Name"] = topic.Name,
                ["Properties"] = new JsonObject
                {
                    ["DefaultMessageTimeToLive"] = timeToLive,
                    ["DuplicateDetectionHistoryTimeWindow"] = Duration(
                        Min(Settings.DuplicateDetectionWindow, EmulatorMaxDuplicateDetectionWindow)),
                    ["RequiresDuplicateDetection"] = true,
                },
                [EmulatorSubscriptions] = subscriptions,
            });
        }

        var config = new JsonObject
        {
            ["UserConfig"] = new JsonObject
            {
                ["Namespaces"] = new JsonArray(
                    new JsonObject
                    {
                        ["Name"] = EmulatorNamespace,
                        ["Queues"] = new JsonArray(),
                        [EmulatorTopics] = topics
                    }),
                ["Logging"] = new JsonObject { ["Type"] = "Console" },
            },
        };
        return config.ToJsonString(Indented);
    }

    /// <summary>
    /// Compares declared infrastructure (JSON in the shape of <see cref="ToJson"/>, e.g. the file Bicep loads) with
    /// this topology: missing and extra topics and subscriptions, and every property and rule that differs. Extra
    /// properties in the declaration are ignored.
    /// </summary>
    /// <param name="declaredJson">The declared topology.</param>
    /// <returns>One line per difference; empty when they match.</returns>
    public IReadOnlyList<string> FindDifferences(string declaredJson)
    {
        ArgumentException.ThrowIfNullOrEmpty(declaredJson);
        var expected = ToJsonNode();
        var declared = JsonNode.Parse(declaredJson) ?? new JsonObject();
        var differences = new List<string>();
        Compare(
            "Topic",
            Entities(expected, "topics", topic => (string?)topic["name"]),
            Entities(declared, "topics", topic => (string?)topic["name"]),
            differences);
        Compare(
            "Subscription",
            Entities(expected, "subscriptions", SubscriptionKey),
            Entities(declared, "subscriptions", SubscriptionKey),
            differences);
        return differences;
    }

    private JsonObject ToJsonNode()
    {
        var topics = new JsonArray();
        foreach (var topic in Topics)
        {
            topics.Add(new JsonObject
            {
                ["name"] = topic.Name,
                ["module"] = topic.Module,
                ["properties"] = new JsonObject
                {
                    ["requiresDuplicateDetection"] = true,
                    ["duplicateDetectionHistoryTimeWindow"] = Duration(Settings.DuplicateDetectionWindow),
                    ["defaultMessageTimeToLive"] = Duration(Settings.MessageTimeToLive),
                    ["supportOrdering"] = true,
                },
            });
        }

        var subscriptions = new JsonArray();
        foreach (var subscription in Subscriptions)
        {
            subscriptions.Add(new JsonObject
            {
                ["topic"] = subscription.Topic,
                ["name"] = subscription.Name,
                ["subscription"] = subscription.Subscription,
                ["module"] = subscription.Module,
                ["messageType"] = subscription.MessageType,
                ["properties"] = new JsonObject
                {
                    ["requiresSession"] = true,
                    ["maxDeliveryCount"] = Settings.MaxDeliveryCount,
                    ["lockDuration"] = Duration(Settings.LockDuration),
                    ["defaultMessageTimeToLive"] = Duration(Settings.MessageTimeToLive),
                    ["deadLetteringOnMessageExpiration"] = true,
                    ["deadLetteringOnFilterEvaluationExceptions"] = true,
                },
                ["rule"] = new JsonObject
                {
                    ["name"] = RuleName,
                    ["properties"] = new JsonObject
                    {
                        ["filterType"] = "CorrelationFilter",
                        ["correlationFilter"] = new JsonObject { ["label"] = subscription.MessageType },
                    },
                },
            });
        }

        return new JsonObject { ["topics"] = topics, ["subscriptions"] = subscriptions };
    }

    private static void Compare(
        string kind,
        Dictionary<string, JsonNode> expected,
        Dictionary<string, JsonNode> declared,
        List<string> differences)
    {
        foreach (var (key, entity) in expected)
        {
            if (!declared.TryGetValue(key, out var actual))
            {
                differences.Add($"{kind} '{key}' is missing ({Describe(entity)}).");
                continue;
            }

            foreach (var (property, value) in entity.AsObject())
            {
                if (value is JsonObject { Count: > 0 } properties && property == "properties")
                {
                    foreach (var (name, setting) in properties)
                    {
                        AddIfDifferent(
                            $"{kind} '{key}' property {name}",
                            setting,
                            actual["properties"]?[name],
                            differences);
                    }
                }
                else
                {
                    AddIfDifferent($"{kind} '{key}' {property}", value, actual[property], differences);
                }
            }
        }

        differences.AddRange(
            declared.Keys.Where(key => !expected.ContainsKey(key)).Select(
                key => $"{kind} '{key}' is declared but not in the registry."));
    }

    private static void AddIfDifferent(string what, JsonNode? expected, JsonNode? actual, List<string> differences)
    {
        if (!JsonNode.DeepEquals(expected, actual))
        {
            differences.Add($"{what} is {actual?.ToJsonString() ?? "absent"}, expected {expected?.ToJsonString()}.");
        }
    }

    private static Dictionary<string, JsonNode> Entities(JsonNode root, string array, Func<JsonNode, string?> key)
    {
        var entities = new Dictionary<string, JsonNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var entity in root[array]?.AsArray() ?? [])
        {
            if (entity is not null && key(entity) is { } name)
            {
                entities[name] = entity;
            }
        }

        return entities;
    }

    private static string? SubscriptionKey(JsonNode subscription) =>
        $"{(string?)subscription["topic"]}/{(string?)subscription["name"]}";

    private static string Describe(JsonNode entity) =>
        (string?)entity["messageType"] is { } messageType
            ? $"module {(string?)entity["module"]}, message type {messageType}"
            : $"module {(string?)entity["module"]}";

    private static void ThrowIfColliding(IEnumerable<(string Name, string Source)> names, string kind)
    {
        var collision =
            names.GroupBy(name => name.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(
                group => group.Count() > 1);
        if (collision is not null)
        {
            throw new InvalidOperationException(
                $"{kind}s {string.Join(" and ", collision.Select(name => $"'{name.Source}'"))} get the same Service "
                + $"Bus name '{collision.Key}' "
                + "(Service Bus names ignore case). Rename a module or message type.");
        }
    }

    private static string ModuleOf(string messageType)
    {
        var dot = messageType.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 ? messageType[..dot] : messageType;
    }

    private static string TopicName(string module) => ServiceBusNames.Fit(module, ServiceBusNames.MaxTopicNameLength);

    private static TimeSpan Min(TimeSpan value, TimeSpan max) => value < max ? value : max;

    private static string Duration(TimeSpan value) => XmlConvert.ToString(value);
}
