using Verify =
    Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Messaging.RepeatedEffectAnalyzer>;

namespace Moderato.Analyzers.Tests.Messaging;

/// <summary>
/// MOD0602: a message handler or job gives what it starts outside its save a key that is the same on every run.
/// </summary>
public sealed class RepeatingAnEffect
{
    private const string Shapes = """

        public sealed record OrderPaid(Guid OrderId);
        public sealed record OrderArgs(Guid OrderId);

        public readonly record struct ReceiptId(Guid Value)
        {
            public static ReceiptId New() => new(Guid.NewGuid());
        }

        public interface IProvider
        {
            Task RefundAsync(Guid orderId, string idempotencyKey);
        }

        namespace Moderato.Messaging.Abstractions
        {
            public interface IIntegrationEventHandler<T>;
        }

        namespace Moderato.Http
        {
            public static class HttpRequestMessageExtensions
            {
                public static System.Net.Http.HttpRequestMessage WithIdempotencyKey(this System.Net.Http.HttpRequestMessage request, string? key = null) => request;
            }
        }

        namespace Moderato.Jobs.Abstractions
        {
            public interface IJob<T>;

            public sealed record JobOptions
            {
                public static JobOptions Default { get; } = new();
                public string? DeduplicationKey { get; init; }
                public static JobOptions Deduplicate(string key) => new() { DeduplicationKey = key };
            }

            public interface IJobScheduler
            {
                Task EnqueueAsync<T>(T args, JobOptions options);
            }

            public static class JobSchedulerExtensions
            {
                public static Task EnqueueAsync<T>(this IJobScheduler scheduler, T args) => scheduler.EnqueueAsync(args, JobOptions.Default);
            }
        }
        """;

    private static Task VerifyRunAsync(string body, string contract = "IIntegrationEventHandler<OrderPaid>") =>
        Verify.VerifyAsync(
            $$"""
            using Moderato.Http;
            using Moderato.Jobs.Abstractions;
            using Moderato.Messaging.Abstractions;

            public sealed class SendReceipt(IJobScheduler jobs, IProvider provider) : {{contract}}
            {
                public async Task RunAsync(OrderPaid message, System.Net.Http.HttpRequestMessage request)
                {
                    await Task.Yield();
                    {{body}}
                }

                public bool Equals(string? other) => false;
            }
            """ + Shapes,
            "Banking.Application");

    [Theory]
    [InlineData("await jobs.{|MOD0602:EnqueueAsync|}(new OrderArgs(message.OrderId));")]
    [InlineData("await jobs.{|MOD0602:EnqueueAsync|}(new OrderArgs(message.OrderId), JobOptions.Default);")]
    [InlineData(
        "await jobs.EnqueueAsync(new OrderArgs(message.OrderId), "
        + "JobOptions.{|MOD0602:Deduplicate|}($\"r-{Guid.NewGuid()}\"));")]
    [InlineData("request.{|MOD0602:WithIdempotencyKey|}();")]
    [InlineData("request.{|MOD0602:WithIdempotencyKey|}(ReceiptId.New().ToString());")]
    [InlineData(
        "var key = Guid.CreateVersion7(); "
        + "await provider.{|MOD0602:RefundAsync|}(message.OrderId, key.ToString());")]
    public Task An_effect_with_no_key_or_a_new_key_per_run_is_reported(string body) => VerifyRunAsync(body);

    [Theory]
    [InlineData("new JobOptions()")]
    [InlineData("new()")]
    [InlineData("new JobOptions { DeduplicationKey = null }")]
    [InlineData("new JobOptions { DeduplicationKey = Guid.NewGuid().ToString() }")]
    [InlineData("JobOptions.Default with { }")]
    [InlineData("JobOptions.Default with { DeduplicationKey = $\"r-{Guid.NewGuid()}\" }")]
    [InlineData("message.OrderId == default ? JobOptions.Deduplicate(\"none\") : new JobOptions()")]
    public async Task Options_with_no_key_or_a_new_key_per_run_are_reported(string options)
    {
        await VerifyRunAsync(
            $"await jobs.{{|MOD0602:EnqueueAsync|}}(new OrderArgs(message.OrderId), {options});",
            "IJob<OrderArgs>");
        await VerifyRunAsync(
            $"JobOptions options = {options}; "
            + "await jobs.{|MOD0602:EnqueueAsync|}(new OrderArgs(message.OrderId), options);");
    }

    [Theory]
    [InlineData("new JobOptions { DeduplicationKey = $\"receipt-{message.OrderId}\" }")]
    [InlineData("JobOptions.Default with { DeduplicationKey = message.OrderId.ToString() }")]
    [InlineData("JobOptions.Deduplicate(\"receipt\") with { }")]
    public Task Options_with_a_key_of_the_message_are_not_reported(string options) =>
        VerifyRunAsync($"await jobs.EnqueueAsync(new OrderArgs(message.OrderId), {options});");

    [Fact]
    public Task Options_that_get_their_key_later_are_not_reported() => VerifyRunAsync("""
        var options = new JobOptions();
        options = JobOptions.Deduplicate($"receipt-{message.OrderId}");
        await jobs.EnqueueAsync(new OrderArgs(message.OrderId), options);
        """);

    [Fact]
    public Task Options_without_a_key_in_one_branch_are_reported() => VerifyRunAsync("""
        var none = new JobOptions();
        var options = message.OrderId == default ? none with { DeduplicationKey = "receipt" } : none;
        await jobs.{|MOD0602:EnqueueAsync|}(new OrderArgs(message.OrderId), options);
        """);

    [Theory]
    [InlineData("JobOptions options = {|CS0165:options|} with { DeduplicationKey = \"receipt\" };")]
    [InlineData("JobOptions options = {|CS0841:other|} with { }, other = options with { };")]
    public Task Options_that_read_themselves_give_only_the_compiler_error(string declaration) =>
        VerifyRunAsync($"{declaration} await jobs.EnqueueAsync(new OrderArgs(message.OrderId), options);");

    [Fact]
    public Task A_job_is_checked_too() =>
        VerifyRunAsync("await jobs.{|MOD0602:EnqueueAsync|}(new OrderArgs(message.OrderId));", "IJob<OrderArgs>");

    [Fact]
    public Task A_key_of_the_message_and_a_new_id_that_is_no_key_are_not_reported() => VerifyRunAsync("""
        var receipt = ReceiptId.New();
        await jobs.EnqueueAsync(new OrderArgs(receipt.Value), JobOptions.Deduplicate($"receipt-{message.OrderId}"));
        request.WithIdempotencyKey(message.OrderId.ToString());
        await provider.RefundAsync(message.OrderId, $"refund-{message.OrderId}");
        """);

    [Fact]
    public Task A_class_that_runs_once_is_not_reported() =>
        VerifyRunAsync("await jobs.EnqueueAsync(new OrderArgs(message.OrderId));", "IEquatable<string>");
}
