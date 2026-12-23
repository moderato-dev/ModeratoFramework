using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class HandlersAndCancellation : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Handlers_whose_public_methods_take_a_cancellation_token_conform()
    {
        var application = _sample.Add("Banking.Application", """
            using System.Threading;
            using System.Threading.Tasks;
            namespace Banking.Application.Accounts
            {
                public sealed class OpenAccountHandler { public Task HandleAsync(string name, CancellationToken cancellationToken) => Task.CompletedTask; }
                public sealed class Helper { public Task Run() => Task.CompletedTask; }
            }
            """);

        ModuleConventions.For(module => module.Application(application)).HandlersTakeCancellationToken();
    }

    [Fact]
    public void Every_public_handler_method_without_a_cancellation_token_is_listed()
    {
        var application = _sample.Add("Banking.Application", """
            using System.Threading;
            using System.Threading.Tasks;
            namespace Banking.Application.Accounts
            {
                public sealed class OpenAccountHandler { public Task HandleAsync(string name, CancellationToken cancellationToken) => Task.CompletedTask; }
                public sealed class CloseAccountHandler
                {
                    public Task HandleAsync(string id) => Task.CompletedTask;
                    public Task ReopenAsync() => Task.CompletedTask;
                    private Task Internal() => Task.CompletedTask;
                }
                public sealed class Helper { public Task Run() => Task.CompletedTask; }
            }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Application(application)).HandlersTakeCancellationToken());

        Assert.Contains("CloseAccountHandler.HandleAsync", message, StringComparison.Ordinal);
        Assert.Contains("CloseAccountHandler.ReopenAsync", message, StringComparison.Ordinal);
        Assert.DoesNotContain("OpenAccountHandler", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Helper", message, StringComparison.Ordinal);
        Assert.DoesNotContain("Internal", message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_authorization_handler_is_no_use_case_handler_and_needs_no_cancellation_token()
    {
        _sample.Add("Microsoft.AspNetCore.Authorization", """
            namespace Microsoft.AspNetCore.Authorization
            {
                public interface IAuthorizationHandler { }
                public abstract class AuthorizationHandler<TRequirement, TResource> : IAuthorizationHandler { }
            }
            """);
        var application = _sample.Add("Banking.Application", """
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            namespace Banking.Application.Accounts
            {
                public sealed class AccountAuthorizationHandler : AuthorizationHandler<string, string>
                {
                    public static bool CanReadEveryAccount(string user) => user.Length > 0;
                }
                public sealed class CloseAccountHandler { public Task HandleAsync(string id) => Task.CompletedTask; }
            }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Application(application)).HandlersTakeCancellationToken());

        Assert.Contains("CloseAccountHandler.HandleAsync", message, StringComparison.Ordinal);
        Assert.DoesNotContain("AccountAuthorizationHandler", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_without_the_assemblies_it_needs_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(() => ModuleConventions.For(_ => { }).HandlersTakeCancellationToken());
}
