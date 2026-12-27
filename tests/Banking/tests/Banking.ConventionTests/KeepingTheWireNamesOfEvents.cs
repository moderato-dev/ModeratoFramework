using System.Reflection;
using Moderato.Contracts;

namespace Banking.ConventionTests;

public sealed class KeepingTheWireNamesOfEvents
{
    [Fact]
    public void Every_event_keeps_its_published_name_when_its_type_moves()
    {
        string[] published =
        [
            "banking.account-opened.v1",
            "banking.daily-balance-summary.v1",
            "banking.transfer-entry-answered.v1",
            "banking.transfer-entry-requested.v1",
            "banking.transfer-started.v1",
            "banking.welcome-bonus-due.v1",
        ];

        Assert.Equal(published, NamesIn("Banking.Application.Contracts"));
    }

    private static string[] NamesIn(params string[] contracts) =>
    [
        .. contracts
            .SelectMany(contract => Assembly.Load(contract).GetTypes())
            .Where(type => typeof(IIntegrationEvent).IsAssignableFrom(type) && !type.IsInterface)
            .Select(type => (string)type.GetProperty("MessageType")!.GetValue(null)!)
            .Order(StringComparer.Ordinal),
    ];
}
