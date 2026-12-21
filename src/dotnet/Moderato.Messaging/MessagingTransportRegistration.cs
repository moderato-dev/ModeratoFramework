using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Messaging;

// The services the host's transport registered, so a test fixture can replace the transport.
internal sealed record MessagingTransportRegistration(IReadOnlyList<ServiceDescriptor> Descriptors);
