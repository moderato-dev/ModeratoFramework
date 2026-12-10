using Xunit;

namespace Moderato.Contracts.Tests;

public sealed class AnIntegrationEvent
{
    private sealed record AccountOpenedIntegrationEvent(Guid AccountId) : IIntegrationEvent;

    [Fact]
    public void Is_a_plain_record_marked_for_other_modules() =>
        Assert.IsAssignableFrom<IIntegrationEvent>(new AccountOpenedIntegrationEvent(Guid.Empty));
}
