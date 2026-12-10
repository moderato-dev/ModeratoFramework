using Xunit;
using Xunit.Sdk;

namespace Moderato.Testing.Architecture.Tests.Fixtures;

internal static class Violations
{
    /// <summary>Runs a convention check that must fail and returns the failure message.</summary>
    public static string Of(Action check) => Assert.ThrowsAny<XunitException>(check).Message;
}
