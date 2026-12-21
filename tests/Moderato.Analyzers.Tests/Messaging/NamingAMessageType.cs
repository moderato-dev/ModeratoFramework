using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.Messaging.MessageTypeNameAnalyzer>;

namespace Moderato.Analyzers.Tests.Messaging;

public sealed class NamingAMessageType
{
    // The Moderato.Contracts shape the rule recognises.
    private const string Contracts = """

        namespace Moderato.Contracts
        {
            public interface IIntegrationEvent;

            public interface IIntegrationEvent<TSelf> : IIntegrationEvent
                where TSelf : IIntegrationEvent<TSelf>
            {
                static abstract string MessageType { get; }
            }
        }
        """;

    [Fact]
    public Task Not_shaped_module_dot_kebab_name_dot_version_is_reported() => Verify.VerifyAsync("""
        using Moderato.Contracts;

        public sealed record AccountOpened(long AccountId) : IIntegrationEvent<AccountOpened>
        {
            public static string MessageType => {|MOD0601:"banking.account-opened"|};
        }

        public sealed record AccountClosed(long AccountId) : IIntegrationEvent<AccountClosed>
        {
            public static string MessageType { get; } = {|MOD0601:"banking.AccountClosed.v1"|};
        }

        public sealed record AccountFrozen(long AccountId) : IIntegrationEvent<AccountFrozen>
        {
            private const string Name = "Banking.account-frozen.v1";

            public static string MessageType => {|MOD0601:Name|};
        }

        public sealed record AccountMoved(long AccountId) : IIntegrationEvent<AccountMoved>
        {
            public static string MessageType
            {
                get { return {|MOD0601:"banking.account-moved.v0"|}; }
            }
        }
        """ + Contracts);

    [Fact]
    public Task Shaped_module_dot_kebab_name_dot_version_is_not_reported() => Verify.VerifyAsync("""
        using Moderato.Contracts;

        public static class Names
        {
            public const string Reopened = "banking.account-reopened.v2";
        }

        public sealed record AccountOpened(long AccountId) : IIntegrationEvent<AccountOpened>
        {
            public static string MessageType => "banking.account-opened.v1";
        }

        public sealed record AccountReopened(long AccountId) : IIntegrationEvent<AccountReopened>
        {
            public static string MessageType => Names.Reopened;
        }

        public sealed record AuditRecorded(long Id) : IIntegrationEvent<AuditRecorded>
        {
            public static string MessageType => "moderatoAudit.billing.audit-recorded.v12";
        }
        """ + Contracts);

    [Fact]
    public Task Implemented_explicitly_or_as_a_constant_interpolated_string_is_checked_too() => Verify.VerifyAsync("""
        using Moderato.Contracts;

        public sealed record AccountOpened(long AccountId) : IIntegrationEvent<AccountOpened>
        {
            static string IIntegrationEvent<AccountOpened>.MessageType => {|MOD0601:"banking.account_opened.v1"|};
        }

        public sealed record AccountClosed(long AccountId) : IIntegrationEvent<AccountClosed>
        {
            private const string Module = "banking";

            public static string MessageType => {|MOD0601:$"{Module}.account-closed"|};
        }

        public sealed record AccountMoved(long AccountId) : IIntegrationEvent<AccountMoved>
        {
            private const string Module = "banking";

            public static string MessageType => $"{Module}.account-moved.v1";
        }

        public sealed record AccountFrozen(long AccountId) : IIntegrationEvent<AccountFrozen>
        {
            static string IIntegrationEvent<AccountFrozen>.MessageType => "banking.account-frozen.v1";
        }
        """ + Contracts);

    [Fact]
    public Task Inherited_from_a_base_type_is_not_checked_at_build_time() => Verify.VerifyAsync("""
        using Moderato.Contracts;

        public abstract record BankingEvent
        {
            public static string MessageType => "not checked here: the registration checks it on start";
        }

        public sealed record AccountOpened(long AccountId) : BankingEvent, IIntegrationEvent<AccountOpened>;
        """ + Contracts);

    [Fact]
    public Task Computed_at_run_time_or_outside_an_integration_event_is_not_checked() => Verify.VerifyAsync("""
        using Moderato.Contracts;

        public sealed record AccountOpened(long AccountId) : IIntegrationEvent<AccountOpened>
        {
            public static string MessageType => string.Concat("banking", ".account-opened.v1");
        }

        public sealed class Envelope
        {
            public static string MessageType => "not a wire name";
        }
        """ + Contracts);
}
