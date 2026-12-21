using Verify = Moderato.Analyzers.Tests.Infrastructure.CodeFixSpec<
    Moderato.Analyzers.Time.SystemClockAnalyzer,
    Moderato.Analyzers.CodeFixes.Time.UseTimeProviderCodeFixProvider>;

namespace Moderato.Analyzers.Tests.Time;

public sealed class UsingTheTimeProviderInScope
{
    [Fact]
    public Task Replaces_DateTimeOffset_UtcNow_with_a_primary_constructor_parameter() => Verify.VerifyAsync(
        """
        public sealed class Handler(TimeProvider time)
        {
            public DateTimeOffset OpenedAt() => {|MOD0301:DateTimeOffset.UtcNow|};
        }
        """,
        """
        public sealed class Handler(TimeProvider time)
        {
            public DateTimeOffset OpenedAt() => time.GetUtcNow();
        }
        """);

    [Fact]
    public Task Replaces_DateTimeOffset_Now_and_DateTime_UtcNow_with_a_parameter() => Verify.VerifyAsync(
        """
        public static class Account
        {
            public static (DateTimeOffset, DateTime) Stamp(TimeProvider clock) =>
                ({|MOD0301:DateTimeOffset.Now|}, {|MOD0301:DateTime.UtcNow|});
        }
        """,
        """
        public static class Account
        {
            public static (DateTimeOffset, DateTime) Stamp(TimeProvider clock) =>
                (clock.GetLocalNow(), clock.GetUtcNow().UtcDateTime);
        }
        """);

    [Fact]
    public Task Uses_a_field_in_an_instance_member() => Verify.VerifyAsync(
        """
        public sealed class Handler
        {
            private readonly TimeProvider _time = TimeProvider.System;
            public DateTimeOffset At() => {|MOD0301:DateTimeOffset.UtcNow|};
        }
        """,
        """
        public sealed class Handler
        {
            private readonly TimeProvider _time = TimeProvider.System;
            public DateTimeOffset At() => _time.GetUtcNow();
        }
        """);

    [Fact]
    public Task Offers_nothing_without_a_usable_TimeProvider_or_for_local_time_with_a_different_Kind() =>
        Verify.VerifyAsync(
        """
        public sealed class Handler
        {
            private readonly TimeProvider _time = TimeProvider.System;
            public static DateTimeOffset Static() => {|MOD0301:DateTimeOffset.UtcNow|};
            public DateTime Local() => {|MOD0301:DateTime.Now|};
            public DateTime Today() => {|MOD0301:DateTime.Today|};
        }
        """,
        """
        public sealed class Handler
        {
            private readonly TimeProvider _time = TimeProvider.System;
            public static DateTimeOffset Static() => {|MOD0301:DateTimeOffset.UtcNow|};
            public DateTime Local() => {|MOD0301:DateTime.Now|};
            public DateTime Today() => {|MOD0301:DateTime.Today|};
        }
        """);
}
