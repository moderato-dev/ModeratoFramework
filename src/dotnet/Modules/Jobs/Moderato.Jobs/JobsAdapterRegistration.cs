using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Jobs;

// The services the host's job adapter registered, so a test fixture can replace the adapter.
internal sealed record JobsAdapterRegistration(IReadOnlyList<ServiceDescriptor> Descriptors);
