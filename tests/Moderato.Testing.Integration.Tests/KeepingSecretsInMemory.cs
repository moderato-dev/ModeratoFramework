using Moderato.Settings;
using Moderato.Settings.Tests;

namespace Moderato.Testing.Integration.Tests;

public sealed class KeepingSecretsInMemory : SecretStoreTests
{
    protected override ISecretStore Store { get; } = new InMemorySecretStore();
}
