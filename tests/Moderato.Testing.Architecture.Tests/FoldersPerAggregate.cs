using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class FoldersPerAggregate : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_module_with_a_folder_per_aggregate_and_its_events_errors_handlers_and_jobs_subfolders_conforms()
    {
        var (shared, domain, application, api) = Module(
            errorsNamespace: "Banking.Domain.Shared.Accounts.Errors",
            eventsNamespace: "Banking.Domain.Accounts.Events",
            handlersNamespace: "Banking.Application.Accounts",
            eventHandlersNamespace: "Banking.Application.Accounts.EventHandlers",
            jobsNamespace: "Banking.Application.Accounts.Jobs",
            endpointsNamespace: "Banking.Api.Accounts");

        Conventions(shared, domain, application, api).FoldersFollowTheAggregate();
    }

    [Fact]
    public void Every_type_outside_its_aggregate_folder_is_listed()
    {
        var (shared, domain, application, api) = Module(
            errorsNamespace: "Banking.Domain.Shared.Accounts",
            eventsNamespace: "Banking.Domain.Accounts",
            handlersNamespace: "Banking.Application.Accounts.OpenAccount",
            eventHandlersNamespace: "Banking.Application.Accounts",
            jobsNamespace: "Banking.Application.Accounts.PayWelcomeBonus",
            endpointsNamespace: "Banking.Api.Accounts.OpenAccount");

        var message = Violations.Of(() => Conventions(shared, domain, application, api).FoldersFollowTheAggregate());

        Assert.Contains("Banking.Domain.Shared.Accounts.AccountErrors", message, StringComparison.Ordinal);
        Assert.Contains("Banking.Domain.Shared.Accounts.OpenAccountError", message, StringComparison.Ordinal);
        Assert.Contains("Banking.Domain.Accounts.AccountOpened", message, StringComparison.Ordinal);
        Assert.Contains(
            "Banking.Application.Accounts.OpenAccount.OpenAccountHandler",
            message,
            StringComparison.Ordinal);
        Assert.Contains("Banking.Application.Accounts.PublishAccountOpened", message, StringComparison.Ordinal);
        Assert.Contains(
            "Banking.Application.Accounts.PayWelcomeBonus.PayWelcomeBonusJob",
            message,
            StringComparison.Ordinal);
        Assert.Contains(
            "Banking.Application.Accounts.PayWelcomeBonus.PayWelcomeBonusArgs",
            message,
            StringComparison.Ordinal);
        Assert.Contains("Banking.Api.Accounts.OpenAccount.OpenAccountEndpoint", message, StringComparison.Ordinal);
        Assert.DoesNotContain("AccountId", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_domain_error_not_nested_in_its_aggregates_errors_class_is_listed()
    {
        var (shared, domain, application, api) = Module(
            errorsNamespace: "Banking.Domain.Shared.Accounts.Errors",
            eventsNamespace: "Banking.Domain.Accounts.Events",
            handlersNamespace: "Banking.Application.Accounts",
            eventHandlersNamespace: "Banking.Application.Accounts.EventHandlers",
            jobsNamespace: "Banking.Application.Accounts.Jobs",
            endpointsNamespace: "Banking.Api.Accounts",
            isBundled: false);

        var message = Violations.Of(() => Conventions(shared, domain, application, api).FoldersFollowTheAggregate());

        Assert.Contains(
            "Banking.Domain.Shared.Accounts.Errors.AccountNotFoundError",
            message,
            StringComparison.Ordinal);
        Assert.DoesNotContain("OpenAccountError", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_without_any_module_assembly_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(_ => { }).FoldersFollowTheAggregate());

    private static ModuleConventions Conventions(
        Assembly shared,
        Assembly domain,
        Assembly application,
        Assembly api) =>
        ModuleConventions.For(module => module.DomainShared(shared).Domain(domain).Application(application).Api(api));

    private (Assembly Shared, Assembly Domain, Assembly Application, Assembly Api) Module(
        string errorsNamespace,
        string eventsNamespace,
        string handlersNamespace,
        string eventHandlersNamespace,
        string jobsNamespace,
        string endpointsNamespace,
        bool isBundled = true)
    {
        var error = isBundled
            ? """
                public static class AccountErrors { public sealed record NotFound() : DomainError("banking.account-not-found"); }
                """
            : """public sealed record AccountNotFoundError() : DomainError("banking.account-not-found");""";
        var shared = _sample.Add("Banking.Domain.Shared", $$"""
            using Moderato.Results;
            namespace Banking.Domain.Shared.Accounts
            {
                public readonly record struct AccountId(long Value);
            }
            namespace {{errorsNamespace}}
            {
                {{error}}
                public abstract record OpenAccountError;
            }
            """);
        var domain = _sample.Add("Banking.Domain", $$"""
            using Moderato.Domain;
            namespace Banking.Domain.Accounts
            {
                public sealed class Account;
            }
            namespace {{eventsNamespace}}
            {
                public sealed record AccountOpened(long AccountId) : IDomainEvent;
            }
            """);
        var application = _sample.Add("Banking.Application", $$"""
            using System.Threading;
            using System.Threading.Tasks;
            using Moderato.Jobs.Abstractions;
            using Moderato.Messaging.Abstractions;
            namespace {{handlersNamespace}}
            {
                public sealed class OpenAccountHandler { public Task HandleAsync(CancellationToken cancellationToken) => Task.CompletedTask; }
            }
            namespace {{eventHandlersNamespace}}
            {
                public sealed class PublishAccountOpened : IDomainEventHandler<{{eventsNamespace}}.AccountOpened>
                {
                    public ValueTask HandleAsync({{eventsNamespace}}.AccountOpened domainEvent, IOutbox outbox, CancellationToken cancellationToken) => ValueTask.CompletedTask;
                }
            }
            namespace {{jobsNamespace}}
            {
                public sealed record PayWelcomeBonusArgs(long AccountId);
                public sealed class PayWelcomeBonusJob : IJob<PayWelcomeBonusArgs>
                {
                    public static string Name => "banking.pay-welcome-bonus";
                    public Task<JobOutcome> ExecuteAsync(PayWelcomeBonusArgs args, JobContext context, CancellationToken cancellationToken) => Task.FromResult(JobOutcome.Succeeded);
                }
            }
            """);
        var api = _sample.Add("Banking.Api", $$"""
            namespace {{endpointsNamespace}}
            {
                public sealed class OpenAccountEndpoint;
            }
            """);
        return (shared, domain, application, api);
    }
}
