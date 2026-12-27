using System.Text.Json;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Events;

namespace Moderato.Modules.Identity.Contracts.Tests;

public sealed class TheAppUserEvents
{
    private static readonly Guid User = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");
    private static readonly Guid Other = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d48");

    [Fact]
    public void Carry_the_wire_names_and_payloads_of_the_decision()
    {
        Assert.Equal(
            ("identity.app-user-created.v1", $$"""{"appUserId":"{{User}}"}"""),
            Wire(new AppUserCreatedIntegrationEvent(User)));
        Assert.Equal(
            ("identity.login-added.v1", $$"""{"appUserId":"{{User}}","loginProvider":"windows"}"""),
            Wire(new LoginAddedIntegrationEvent(User, "windows")));
        Assert.Equal(
            ("identity.login-removed.v1", $$"""{"appUserId":"{{User}}","loginProvider":"windows"}"""),
            Wire(new LoginRemovedIntegrationEvent(User, "windows")));
        Assert.Equal(
            ("identity.app-user-roles-changed.v1", $$"""{"appUserId":"{{User}}","roles":["teller"]}"""),
            Wire(new AppUserRolesChangedIntegrationEvent(User, ["teller"])));
        Assert.Equal(
            ("identity.app-users-merged.v1", $$"""{"survivingAppUserId":"{{User}}","mergedAppUserId":"{{Other}}"}"""),
            Wire(new AppUsersMergedIntegrationEvent(User, Other)));
    }

    private static (string Type, string Body) Wire<TEvent>(TEvent integrationEvent)
        where TEvent : IIntegrationEvent<TEvent> =>
        (TEvent.MessageType, JsonSerializer.Serialize(integrationEvent, JsonSerializerOptions.Web));
}
