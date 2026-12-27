using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Platform.Application;
using Moderato.Modules.Platform.Contracts;

namespace Moderato.Modules.Platform;

/// <summary>The host command <c>dead-letters list</c> and <c>dead-letters replay &lt;message|job&gt; &lt;id&gt;</c>
/// for an operator at a console, called from the host's <c>Program.cs</c>. The list has no content; a replay is
/// audited like the one of the API.</summary>
public static class DeadLettersCommand
{
    /// <summary>The first argument that selects this command.</summary>
    public const string Name = "dead-letters";

    /// <summary>Runs the command; returns 0 done, 1 not found, 2 wrong arguments.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="arguments"><c>list</c>, or <c>replay &lt;message|job&gt; &lt;id&gt;</c>.</param>
    /// <param name="output">Where the answer goes.</param>
    /// <param name="cancellationToken">Cancels the command.</param>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(output);
        await using var scope = services.CreateAsyncScope();
        switch (arguments)
        {
            case ["list"]:
                var items = await scope.ServiceProvider.GetRequiredService<DeadLetterSources>()
                    .ListAsync(kind: null, cancellationToken);
                foreach (var item in items.OrderBy(i => i.At))
                {
                    var line = string.Create(
                        CultureInfo.InvariantCulture,
                        $"{item.Kind}\t{item.Id}\t{item.Type}\t{item.At:O}\t{item.Attempts}\t{item.Source}"
                        + $"\t{item.TenantId}\t{item.Error}");
                    await Say(output, line, cancellationToken);
                }

                return 0;
            case ["replay", var kind, var id] when Enum.TryParse(
                kind,
                ignoreCase: true,
                out DeadLetterKind parsed):
                var result = await scope.ServiceProvider.GetRequiredService<ReplayDeadLetter>()
                    .HandleAsync(
                        new ReplayDeadLetterCommand(new DeadLetterRef { Kind = parsed, Id = id }),
                        cancellationToken);
                await Say(
                    output,
                    result.IsSuccess ? "Replayed." : "Not found: already handled or unknown.",
                    cancellationToken);
                return result.IsSuccess ? 0 : 1;
            default:
                await Say(output, $"Usage: {Name} list | {Name} replay <message|job> <id>", cancellationToken);
                return 2;
        }
    }

    private static Task Say(TextWriter output, string text, CancellationToken cancellationToken) =>
        output.WriteLineAsync(text.AsMemory(), cancellationToken);
}
