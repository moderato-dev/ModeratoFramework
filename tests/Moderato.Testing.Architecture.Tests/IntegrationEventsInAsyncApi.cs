using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class IntegrationEventsInAsyncApi : IDisposable
{
    private readonly Sample _sample = new();
    private readonly System.Reflection.Assembly _contracts;

    public IntegrationEventsInAsyncApi() =>
        _contracts = _sample.Add("Banking.Application.Contracts", """
            namespace Banking.Contracts
            {
                public sealed record AccountOpenedIntegrationEvent(long CustomerId);
                public sealed record AccountClosed(long CustomerId) : Moderato.Contracts.IIntegrationEvent;
                public abstract record BankingEventBase : Moderato.Contracts.IIntegrationEvent;
                public sealed record OpenAccountRequest(string Name);
            }
            """);

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Events_marked_or_named_as_integration_events_that_are_documented_conform() =>
        ModuleConventions.For(module => module.ApplicationContracts(_contracts))
            .EveryIntegrationEventIsDocumented(["AccountOpenedIntegrationEvent", "AccountClosed"]);

    [Fact]
    public void Every_event_missing_from_the_document_is_listed_and_requests_and_abstract_bases_are_not_events()
    {
        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.ApplicationContracts(_contracts)).EveryIntegrationEventIsDocumented(
                []));

        Assert.Contains("AccountOpenedIntegrationEvent", message, StringComparison.Ordinal);
        Assert.Contains("AccountClosed", message, StringComparison.Ordinal);
        Assert.DoesNotContain("OpenAccountRequest", message, StringComparison.Ordinal);
        Assert.DoesNotContain("BankingEventBase", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Documented_names_may_be_full_type_names() =>
        ModuleConventions.For(module => module.ApplicationContracts(_contracts))
            .EveryIntegrationEventIsDocumented(
                ["Banking.Contracts.AccountOpenedIntegrationEvent", "Banking.Contracts.AccountClosed"]);
}
