using Moderato.Analyzers.Tests.Results;
using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Time.SystemClockAnalyzer>;

namespace Moderato.Analyzers.Tests.Time;

public sealed class ReadingTheTime
{
    [Fact]
    public Task From_the_system_clock_is_reported() => Verify.VerifyAsync("""
        public static class Clock
        {
            public static DateTime[] DateTimes() => [{|MOD0301:DateTime.Now|}, {|MOD0301:DateTime.UtcNow|}, {|MOD0301:DateTime.Today|}];
            public static DateTimeOffset[] Offsets() => [{|MOD0301:DateTimeOffset.Now|}, {|MOD0301:System.DateTimeOffset.UtcNow|}];
        }
        """);

    [Fact]
    public Task From_a_TimeProvider_is_not_reported() => Verify.VerifyAsync("""
        public sealed class Clock(TimeProvider time)
        {
            public DateTimeOffset Now() => time.GetUtcNow();
            public DateTime MinValue() => DateTime.MinValue;
            public static string Name() => nameof(DateTime.Now);
            public static TimeProvider System() => TimeProvider.System;
        }
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);
}
