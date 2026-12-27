using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.DataAccess.CommandAuditAnalyzer>;

namespace Moderato.Analyzers.Tests.DataAccess;

public sealed class AuditingACommand
{
    private const string Ports = """
        using System;
        using System.Threading.Tasks;
        using Moderato.Auditing.Abstractions;
        using Moderato.Contracts;

        namespace Moderato.Contracts
        {
            public interface ICommandHandler<in TCommand, TResult>
            {
                Task<TResult> HandleAsync(TCommand command);
            }
        }

        public interface IHallRepository
        {
            Task<string> GetAsync(int id);
            Task<bool> SaveAsync(string hall);
        }

        public interface ISettingsWriter
        {
            Task<bool> ChangeAsync(string layer);
        }

        """;

    private const string Auditing = """

        namespace Moderato.Auditing.Abstractions
        {
            public interface IAuditScopeFactory
            {
                IDisposable Begin(string key);
            }
        }
        """;

    [Theory]
    [InlineData("""return await halls.{|MOD0803:SaveAsync|}("hall");""")]
    [InlineData("""return await settings.{|MOD0803:ChangeAsync|}("tenant");""")]
    public Task A_save_or_a_change_of_settings_without_a_scope_is_reported(string body) => VerifyHandlerAsync(body);

    [Fact]
    public Task A_scope_that_begins_after_the_save_is_reported() => VerifyHandlerAsync("""
        var saved = await halls.{|MOD0803:SaveAsync|}("hall");
        using var audit = audits.Begin("audit.halls.created");
        return saved;
        """);

    [Fact]
    public Task A_scope_before_the_save_is_not_reported() => VerifyHandlerAsync("""
        var hall = await halls.GetAsync(1);
        using var audit = audits.Begin("audit.halls.created");
        return await halls.SaveAsync(hall);
        """);

    [Fact]
    public Task A_save_in_a_helper_of_the_scope_is_not_reported() => VerifyHandlerAsync(
        """
        using var audit = audits.Begin("audit.halls.created");
        return await SaveAsync();
        """,
        """private Task<bool> SaveAsync() => halls.SaveAsync("hall");""");

    [Fact]
    public Task A_handler_that_saves_nothing_is_not_reported() =>
        VerifyHandlerAsync("""return await halls.GetAsync(1) is not null;""");

    [Fact]
    public Task Another_class_that_saves_is_not_reported() => VerifyAsync("""
        public sealed class SeedHalls(IHallRepository halls)
        {
            public Task<bool> RunAsync() => halls.SaveAsync("hall");
        }
        """);

    [Fact]
    public Task Without_the_audit_package_nothing_is_reported() => Verify.VerifyAsync(
        Ports.Replace("using Moderato.Auditing.Abstractions;", string.Empty, StringComparison.Ordinal) + """
        public sealed class CreateHallHandler(IHallRepository halls) : ICommandHandler<string, bool>
        {
            public async Task<bool> HandleAsync(string command) => await halls.SaveAsync(command);
        }
        """,
        "Catalog.Application");

    private static Task VerifyHandlerAsync(string body, string member = "") => VerifyAsync($$"""
        public sealed class CreateHallHandler(
            IHallRepository halls,
            ISettingsWriter settings,
            IAuditScopeFactory audits
        ) : ICommandHandler<string, bool>
        {
            public async Task<bool> HandleAsync(string command)
            {
                {{body}}
            }

            {{member}}
        }
        """);

    private static Task VerifyAsync(string type) => Verify.VerifyAsync(Ports + type + Auditing, "Catalog.Application");
}
