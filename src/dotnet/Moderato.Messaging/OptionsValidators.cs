using Microsoft.Extensions.Options;

namespace Moderato.Messaging;

[OptionsValidator]
internal sealed partial class OutboxRelayOptionsValidator : IValidateOptions<OutboxRelayOptions>;

[OptionsValidator]
internal sealed partial class MessagePumpOptionsValidator : IValidateOptions<MessagePumpOptions>;
