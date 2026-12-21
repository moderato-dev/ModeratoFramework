using Xunit;

namespace Moderato.Contracts.Tests;

public sealed class AnIntegrationEvent
{
    private sealed record AccountOpenedIntegrationEvent(
        Guid AccountId) : IIntegrationEvent<AccountOpenedIntegrationEvent>
    {
        public static string MessageType => "banking.account-opened.v1";
    }

    [Fact]
    public void Is_a_plain_record_marked_for_other_modules() =>
        Assert.IsAssignableFrom<IIntegrationEvent>(new AccountOpenedIntegrationEvent(Guid.Empty));

    [Fact]
    public void Carries_its_wire_name_as_a_static_member() =>
        Assert.Equal("banking.account-opened.v1", WireNameOf<AccountOpenedIntegrationEvent>());

    private static string WireNameOf<TEvent>()
        where TEvent : IIntegrationEvent<TEvent> => TEvent.MessageType;
}
