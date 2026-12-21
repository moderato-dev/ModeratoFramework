using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.DataAccess.HandSerializedJsonAnalyzer>;

namespace Moderato.Analyzers.Tests.DataAccess;

public sealed class SerializingJsonByHandInPersistence
{
    private const string EfCore = """
        using System.Text.Json;

        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext;
        }

        public sealed record OrderLine(string Product, int Quantity);

        """;

    private const string Serializing = """
        public sealed class OrderRow
        {
            public string Lines { get; set; } = "[]";

            public List<OrderLine> Read() => JsonSerializer.{|MOD0403:Deserialize|}<List<OrderLine>>(Lines) ?? [];

            public void Write(List<OrderLine> lines) => Lines = JsonSerializer.{|MOD0403:Serialize|}(lines);
        }
        """;

    [Fact]
    public Task JsonSerializer_in_a_module_infrastructure_project_with_EF_Core_is_reported() =>
        Verify.VerifyAsync(EfCore + Serializing, "Banking.Infrastructure.Database");

    [Fact]
    public Task JsonSerializer_in_an_infrastructure_project_without_EF_Core_is_not_reported() =>
        Verify.VerifyAsync("""
            using System.Text.Json;

            public sealed record Notification(string Reference);

            public static class PspClient
            {
                public static Notification? Read(string body) => JsonSerializer.Deserialize<Notification>(body);
            }
            """, "Banking.Infrastructure.Psp");

    [Fact]
    public Task JsonSerializer_outside_a_module_infrastructure_project_is_not_reported() =>
        Verify.VerifyAsync(EfCore + Serializing.Replace(
            "{|MOD0403:Deserialize|}",
            "Deserialize",
            StringComparison.Ordinal)
            .Replace("{|MOD0403:Serialize|}", "Serialize", StringComparison.Ordinal), "Banking.Api");
}
