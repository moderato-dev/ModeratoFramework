using Moderato.Testing.Integration.TestApp;

namespace Moderato.Testing.Integration.Tests.Fixtures;

internal sealed class FakeGreeter(
    string greeting
) : IGreeter
{
    public string Greet() => greeting;
}
