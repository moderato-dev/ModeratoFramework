using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Layout.CommentAnalyzer>;

namespace Moderato.Analyzers.Tests.Layout;

public sealed class WritingAComment
{
    [Fact]
    public Task A_comment_of_three_lines_is_reported() => Verify.VerifyAsync("""
        public static class Seats
        {
            {|MOD0904:// The first line.
            // The second line.
            // The third line.|}
            public static int Count() => 1;

            {|MOD0904:/* The first line.
               The second line.
               The third line. */|}
            public static int Free() => 1;
        }
        """, "Banking.Domain");

    [Fact]
    public Task A_comment_of_two_lines_and_separate_comments_are_not_reported() => Verify.VerifyAsync("""
        public static class Seats
        {
            // The first line.
            // The second line.

            // Another comment.
            public static int Count() => 1; // One.
            // Two.
            // Three.
            public const string Text = @"
            // Data.
            // Data.
            // Data.
            ";
        }
        """, "Banking.Domain");

    [Fact]
    public Task Region_markers_and_the_wire_up_note_of_a_generated_feature_are_not_counted() => Verify.VerifyAsync("""
        // Wire-up, then delete this comment:
        //   Module: register the handler.
        //   Permissions: add the permission.
        public static class Seats
        {
            // <snippet:seats>
            // The first line.
            // The second line.
            // </snippet:seats>
            public static int Count() => 1;
        }
        """, "Banking.Api");

    [Theory]
    [InlineData("Banking.Domain")]
    [InlineData("Banking.Application")]
    [InlineData("Banking.Host")]
    [InlineData("Banking.Domain.Tests")]
    public Task An_XML_doc_outside_the_API_contract_is_reported(string assemblyName) => Verify.VerifyAsync("""
        {|MOD0905:/// <summary>Seats.</summary>
        /// <remarks>Of a hall.</remarks>|}
        public static class Seats
        {
            {|MOD0905:/// <summary>Counts.</summary>|}
            public static int Count() => 1;
        }
        """, assemblyName);

    [Fact]
    public Task An_XML_doc_on_a_contract_is_not_reported() => Verify.VerifyAsync("""
        /// <summary>A seat.</summary>
        /// <param name="Label">The label.</param>
        /// <remarks>Of a hall.</remarks>
        public sealed record Seat(string Label);
        """, "Banking.Application.Contracts");

    [Fact]
    public Task In_the_shared_domain_an_XML_doc_is_only_for_an_enum() => Verify.VerifyAsync("""
        /// <summary>State of a seat.</summary>
        [Flags]
        public enum SeatState
        {
            /// <summary>Free.</summary>
            Free = 0,
        }

        {|MOD0905:/// <summary>Limits.</summary>|}
        public static class SeatLimits;
        """, "Banking.Domain.Shared");

    [Theory]
    [InlineData("Moderato.Results")]
    [InlineData("Moderato.Modules.Audit")]
    public Task Framework_packages_document_their_public_API(string assemblyName) => Verify.VerifyAsync("""
        /// <summary>Seats.</summary>
        // One.
        // Two.
        // Three.
        public static class Seats;
        """, assemblyName);
}
