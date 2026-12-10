using Microsoft.Extensions.Options;

namespace Moderato.Messaging;

/// <summary>Data annotations of <see cref="OutboxRelayOptions"/>, checked by generated code (no reflection).</summary>
[OptionsValidator]
internal sealed partial class OutboxRelayOptionsValidator : IValidateOptions<OutboxRelayOptions>;

/// <summary>Data annotations of <see cref="MessagePumpOptions"/>, checked by generated code (no reflection).</summary>
[OptionsValidator]
internal sealed partial class MessagePumpOptionsValidator : IValidateOptions<MessagePumpOptions>;
