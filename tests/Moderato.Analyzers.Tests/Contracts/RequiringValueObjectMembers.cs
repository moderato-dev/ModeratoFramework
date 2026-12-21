using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.Contracts.RequiredValueObjectMemberAnalyzer>;

namespace Moderato.Analyzers.Tests.Contracts;

/// <summary>
/// MOD0701: System.Text.Json never calls a converter for an absent member, so a non-nullable value object in a contract
/// must be a constructor parameter or <c>required</c> (ADR-0042).
/// </summary>
public sealed class RequiringValueObjectMembers
{
    // The Moderato shapes the rule recognises, plus one value object.
    private const string Shapes = """

        namespace Moderato.StronglyTypedValues
        {
            public interface IValueObject<TSelf, TValue>
                where TSelf : struct, IValueObject<TSelf, TValue>;
        }

        namespace Moderato.Contracts
        {
            public interface IIntegrationEvent;
        }

        public readonly record struct EmailAddress : Moderato.StronglyTypedValues.IValueObject<EmailAddress, string>;
        """;

    [Fact]
    public Task Optional_non_nullable_value_object_in_a_contracts_assembly_is_reported() => Verify.VerifyAsync("""
        public sealed record RegisterCustomerRequest
        {
            public EmailAddress {|MOD0701:Email|} { get; init; }
        }

        public sealed class ChangeEmailRequest
        {
            public EmailAddress {|MOD0701:Email|} { get; set; }
        }
        """ + Shapes, "Banking.Application.Contracts");

    [Fact]
    public Task Constructor_parameters_required_and_nullable_members_are_not_reported() => Verify.VerifyAsync("""
        public sealed record RegisterCustomerRequest(EmailAddress Email);

        public sealed record ChangeEmailRequest
        {
            public required EmailAddress Email { get; init; }

            public EmailAddress? Backup { get; init; }

            public string Note { get; init; } = "";
        }

        public sealed class InviteRequest(EmailAddress email)
        {
            public EmailAddress Email { get; } = email;
        }
        """ + Shapes, "Banking.Application.Contracts");

    [Fact]
    public Task Integration_event_in_any_assembly_is_checked() => Verify.VerifyAsync("""
        public sealed record CustomerRegistered : Moderato.Contracts.IIntegrationEvent
        {
            public EmailAddress {|MOD0701:Email|} { get; init; }
        }
        """ + Shapes, "Banking.Domain.Shared");

    [Fact]
    public Task Other_assemblies_are_not_checked() => Verify.VerifyAsync("""
        public sealed class CustomerRow
        {
            public EmailAddress Email { get; set; }
        }
        """ + Shapes, "Banking.Infrastructure.Database");
}
