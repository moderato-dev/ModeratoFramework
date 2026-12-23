using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.Architecture.InnerNullGuardAnalyzer>;

namespace Moderato.Analyzers.Tests.Architecture;

public sealed class GuardingAgainstNull
{
    private const string Abstractions = """
        namespace Moderato.Messaging.Abstractions
        {
            public interface IIntegrationEventHandler<in TEvent> { Task HandleAsync(TEvent integrationEvent); }
        }

        namespace Moderato.Jobs.Abstractions
        {
            public interface IJob;
            public interface IJob<in TArgs> : IJob { Task RunAsync(TArgs args); }
        }

        """;

    private const string Guards = """
        public sealed class SeatHolder(string hall)
        {
            private readonly string _hall = hall ?? throw {|MOD0505:new ArgumentNullException(nameof(hall))|};

            public string Hold(string seat)
            {
                {|MOD0505:ArgumentNullException.ThrowIfNull(seat)|};
                return _hall + seat;
            }
        }
        """;

    [Theory]
    [InlineData("Banking.Domain.Shared")]
    [InlineData("Banking.Domain")]
    [InlineData("Banking.Application.Contracts")]
    [InlineData("Banking.Application")]
    public Task A_null_guard_in_domain_or_application_code_is_reported(string assemblyName) =>
        Verify.VerifyAsync(Guards, assemblyName);

    [Theory]
    [InlineData("Banking.Api")]
    [InlineData("Banking.Infrastructure.Database")]
    [InlineData("Banking.Module")]
    [InlineData("Banking.Host")]
    [InlineData("Banking.Domain.Tests")]
    [InlineData("Moderato.Domain")]
    public Task A_null_guard_at_the_edge_is_not_reported(string assemblyName) => Verify.VerifyAsync("""
        public static class Edge
        {
            public static void Read(string body) => ArgumentNullException.ThrowIfNull(body);
        }
        """, assemblyName);

    [Fact]
    public Task Message_and_job_input_may_be_guarded_in_the_application() => Verify.VerifyAsync(Abstractions + """
        public sealed class RecordPayment : Moderato.Messaging.Abstractions.IIntegrationEventHandler<string>
        {
            public Task HandleAsync(string integrationEvent)
            {
                ArgumentNullException.ThrowIfNull(integrationEvent);
                return Task.CompletedTask;
            }

            private static void Record(string payment) => {|MOD0505:ArgumentNullException.ThrowIfNull(payment)|};
        }

        public sealed class ExpireHoldJob : Moderato.Jobs.Abstractions.IJob<string>
        {
            public Task RunAsync(string args)
            {
                ArgumentNullException.ThrowIfNull(args);
                return Task.CompletedTask;
            }
        }
        """, "Banking.Application");
}
