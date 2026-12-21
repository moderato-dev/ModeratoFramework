using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Time.TestSystemClockAnalyzer>;

namespace Moderato.Analyzers.Tests.Time;

/// <summary>
/// MOD0302: a test that takes <c>TimeProvider.System</c> next to a fixture's fixed fake clock breaks once the calendar
/// passes the fake date (#1: idempotency keys expired from 2026-12-11). Tests share the fixture's clock; real time is a
/// stated choice.
/// </summary>
public sealed class UsingTheRealClockInTests
{
    private const string UsesTheRealClock = """
        public sealed class Store(TimeProvider time);
        public static class Setup
        {
            public static Store Create() => new({|MOD0302:TimeProvider.System|});
        }
        """;

    [Fact]
    public Task Is_reported_in_a_test_project() => Verify.VerifyAsync(UsesTheRealClock, "Banking.Domain.Tests");

    [Fact]
    public Task Is_not_reported_in_production_code_where_the_host_registers_the_real_clock() => Verify.VerifyAsync("""
        public sealed class Store(TimeProvider time);
        public static class Setup
        {
            public static Store Create() => new(TimeProvider.System);
        }
        """, "Banking.Application");

    [Fact]
    public Task Is_not_reported_for_a_name_or_for_a_fake_clock() => Verify.VerifyAsync("""
        public static class Setup
        {
            public static string Name() => nameof(TimeProvider.System);
            public static DateTimeOffset Start() => new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        }
        """, "Banking.Domain.Tests");
}
