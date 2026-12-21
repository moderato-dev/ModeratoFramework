using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class EndpointsAndResourceChecks : IDisposable
{
    // Stand-ins with the real full names: the rule matches by name, so the sample needs no ASP.NET Core or
    // Moderato.Context.
    private const string Services = """
        namespace Microsoft.AspNetCore.Authorization { public interface IAuthorizationService { } }
        namespace Moderato.Context { public interface ICurrentUser { } }
        """;

    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Endpoints_that_leave_the_resource_check_to_the_handler_conform()
    {
        _sample.Add("Services", Services);
        var api = _sample.Add("Banking.Api", """
            using System.Threading;
            using System.Threading.Tasks;
            namespace Banking.Api.Accounts
            {
                public sealed class GetAccountHandler { public Task HandleAsync(string id, CancellationToken cancellationToken) => Task.CompletedTask; }
                public sealed class GetAccountEndpoint
                {
                    private static Task HandleAsync(string id, GetAccountHandler handler, CancellationToken cancellationToken) => handler.HandleAsync(id, cancellationToken);
                }
            }
            """);

        ModuleConventions.For(module => module.Api(api)).EndpointsLeaveResourceChecksToHandlers();
    }

    [Fact]
    public void Every_endpoint_member_taking_the_authorization_service_or_the_current_user_is_listed()
    {
        _sample.Add("Services", Services);
        var api = _sample.Add("Banking.Api", """
            using System;
            using System.Threading.Tasks;
            using Microsoft.AspNetCore.Authorization;
            using Moderato.Context;
            namespace Banking.Api.Accounts
            {
                public sealed class GetAccountEndpoint
                {
                    private static Task HandleAsync(string id, IAuthorizationService authorization) => Task.CompletedTask;
                }
                public sealed class CloseAccountEndpoint(ICurrentUser user)
                {
                    public ICurrentUser User { get; } = user;
                }
                public static class OpenAccountEndpoint
                {
                    public static Func<ICurrentUser, string> Map() => user => "open";
                }
                public sealed class ListAccountsEndpoint { private static Task HandleAsync(string filter) => Task.CompletedTask; }
            }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Api(api)).EndpointsLeaveResourceChecksToHandlers());

        Assert.Contains("GetAccountEndpoint.HandleAsync", message, StringComparison.Ordinal);
        Assert.Contains("CloseAccountEndpoint", message, StringComparison.Ordinal);
        Assert.Contains("OpenAccountEndpoint", message, StringComparison.Ordinal);
        Assert.DoesNotContain("ListAccountsEndpoint", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_rule_without_the_api_assembly_is_a_configuration_error() =>
        Assert.Throws<InvalidOperationException>(
            () => ModuleConventions.For(_ => { }).EndpointsLeaveResourceChecksToHandlers());
}
