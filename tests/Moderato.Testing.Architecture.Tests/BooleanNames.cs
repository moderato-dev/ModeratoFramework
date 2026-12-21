using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class BooleanNames : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Booleans_starting_with_Is_Has_Can_Was_or_Had_conform()
    {
        var domain = _sample.Add("Banking.Domain", """
            namespace Banking.Domain
            {
                public sealed class Account
                {
                    private bool _isBlocked;
                    public bool IsBlocked => _isBlocked;
                    public bool HasLimit { get; set; }
                    public bool? CanOpen { get; set; }
                    public void Block(bool isBlocked) => _isBlocked = isBlocked;
                    public bool Check(string name) => name.Length > 0;
                }
                public sealed record Limit(bool IsEnforced);
                public sealed record LimitRaised(bool WasExceeded, bool HadOverride);
            }
            """);

        ModuleConventions.For(module => module.Domain(domain)).BooleansUseVerbPrefix();
    }

    [Fact]
    public void Every_boolean_property_field_and_parameter_without_a_prefix_is_listed()
    {
        var domain = _sample.Add("Banking.Domain", """
            namespace Banking.Domain
            {
                public sealed class Account
                {
                    private bool blocked;
                    public bool Active { get; set; }
                    public bool? Island { get; set; }
                    public void Block(bool enabled) => blocked = enabled;
                    public bool IsFine { get; set; }
                }
            }
            """);

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Domain(domain)).BooleansUseVerbPrefix());

        Assert.Contains("Account.blocked", message, StringComparison.Ordinal);
        Assert.Contains("Account.Active", message, StringComparison.Ordinal);
        Assert.Contains("Account.Island", message, StringComparison.Ordinal);
        Assert.Contains("Account.Block(enabled)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("IsFine", message, StringComparison.Ordinal);
        Assert.DoesNotContain("BackingField", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_record_parameter_is_reported_once_not_again_as_its_property()
    {
        var domain = _sample.Add(
            "Banking.Domain",
            "namespace Banking.Domain { public sealed record Limit(bool Enforced); }");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Domain(domain)).BooleansUseVerbPrefix());

        Assert.Single(message.Split('\n'), line => line.Contains("Enforced", StringComparison.Ordinal));
    }

    [Fact]
    public void Names_chosen_by_a_base_type_or_interface_are_not_reported()
    {
        _sample.Add("Acme.Toggles", """
            namespace Acme.Toggles
            {
                public interface IToggle { bool Enabled { get; } void Set(bool enabled); }
                public abstract class ToggleBase { public abstract bool Active { get; } public virtual void Flip(bool on) { } }
            }
            """);
        var domain = _sample.Add("Banking.Domain", """
            namespace Banking.Domain
            {
                public sealed class Lamp : Acme.Toggles.ToggleBase, Acme.Toggles.IToggle
                {
                    public bool Enabled => true;
                    public void Set(bool enabled) { }
                    public override bool Active => true;
                    public override void Flip(bool on) { }
                }
            }
            """);

        ModuleConventions.For(module => module.Domain(domain)).BooleansUseVerbPrefix();
    }

    [Fact]
    public void Every_configured_layer_is_checked()
    {
        var application = _sample.Add(
            "Banking.Application",
            "namespace Banking.Application { public sealed class Handler { public bool Done { get; set; } } }");
        var api = _sample.Add(
            "Banking.Api",
            "namespace Banking.Api { public sealed class Endpoint { public bool Done { get; set; } } }");

        var message = Violations.Of(
            () => ModuleConventions.For(module => module.Application(application).Api(api)).BooleansUseVerbPrefix());

        Assert.Contains("Handler.Done", message, StringComparison.Ordinal);
        Assert.Contains("Endpoint.Done", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Code_of_source_generators_is_not_the_modules_naming()
    {
        var api = _sample.Add("Banking.Api", """
            namespace Banking.Api
            {
                file sealed class XmlComment
                {
                    public bool Deprecated { get; set; }
                }

                [System.CodeDom.Compiler.GeneratedCode("RegexGenerator", "11.0")]
                internal sealed class Utilities
                {
                    internal static bool s_hasTimeout;
                }
            }
            """);

        ModuleConventions.For(module => module.Api(api)).BooleansUseVerbPrefix();
    }
}
