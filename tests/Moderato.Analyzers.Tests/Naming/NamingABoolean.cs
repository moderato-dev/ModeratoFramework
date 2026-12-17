using Moderato.Analyzers.Tests.Results;
using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Naming.BooleanNameAnalyzer>;

namespace Moderato.Analyzers.Tests.Naming;

public sealed class NamingABoolean
{
    [Fact]
    public Task Without_Is_Has_or_Can_is_reported_on_properties_fields_and_parameters() => Verify.VerifyAsync("""
        public sealed class Customer(bool {|MOD0201:blocked|})
        {
            private bool {|MOD0201:_active|};
            public bool {|MOD0201:Blocked|} { get; } = blocked;
            public bool? {|MOD0201:Verified|} { get; init; }
            public static bool {|MOD0201:Enabled|};
            public void Block(bool {|MOD0201:permanent|}) => _active = !permanent;
        }

        public interface ICustomers
        {
            bool Exists(long id, bool {|MOD0201:includeDeleted|});
        }

        public sealed record Account(bool {|MOD0201:Closed|});
        """);

    [Fact]
    public Task Where_the_prefix_is_only_the_start_of_a_word_is_reported() => Verify.VerifyAsync("""
        public sealed class Place
        {
            public bool {|MOD0201:Island|} { get; init; }
            public bool {|MOD0201:Cancelled|} { get; init; }
            public bool {|MOD0201:Hash|} { get; init; }
            public bool {|MOD0201:Washed|} { get; init; }
            public bool {|MOD0201:Hadron|} { get; init; }
        }
        """);

    [Fact]
    public Task Starting_with_Was_or_Had_reads_as_a_past_tense_question_and_is_not_reported() => Verify.VerifyAsync("""
        public sealed record TicketCancelled(bool WasOnSale, bool hadRefund)
        {
            private bool _wasRefunded = hadRefund;
            public bool HadDiscount { get; init; } = WasOnSale;
            public void Refund(bool wasPartial) => _wasRefunded = !wasPartial;
        }
        """);

    [Fact]
    public Task Starting_with_Is_Has_or_Can_in_any_casing_style_is_not_reported() => Verify.VerifyAsync("""
        public sealed class Customer(bool isBlocked, bool hasAccounts)
        {
            private bool _isActive = isBlocked && hasAccounts;
            public bool IsBlocked { get; } = isBlocked;
            public bool HasAccounts { get; } = hasAccounts;
            public bool CanOpenAccount => !IsBlocked && !_isActive;
            public bool? IsVerified { get; init; }
            public const bool IsEnabledByDefault = true;
            public void Block(bool isPermanent) => _isActive = !isPermanent;
        }

        public sealed record Account(bool IsClosed);
        """);

    [Fact]
    public Task Whose_name_is_chosen_elsewhere_is_not_reported() => Verify.VerifyAsync("""
        public interface IFeature
        {
            bool IsOn { get; }
            void Switch(bool isOn);
        }

        public abstract class Base
        {
            public abstract bool IsReady { get; }
            public abstract void Set(bool isReady);
        }

        public sealed class Feature : Base, IFeature, IDisposable
        {
            public bool IsOn => true;
            public void Switch(bool on) { }
            public override bool IsReady => true;
            public override void Set(bool ready) { }
            public override bool Equals(object? obj) => obj is Feature;
            public override int GetHashCode() => 1;
            public void Dispose() => Dispose(true);
            private void Dispose(bool disposing) { }
            public static bool operator ==(Feature left, Feature right) => left.Equals(right);
            public static bool operator !=(Feature left, Feature right) => !left.Equals(right);
        }

        public static class Extensions
        {
            public static string ToYesNo(this bool value) => value ? "yes" : "no";
        }

        public sealed class Methods
        {
            public bool TryOpen() => true;
            public void Handle(Func<bool, bool> predicate)
            {
                var found = predicate(true);
                Func<bool, int> toInt = flag => flag ? 1 : 0;
                Console.WriteLine(toInt(found));
            }
        }
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);
}
