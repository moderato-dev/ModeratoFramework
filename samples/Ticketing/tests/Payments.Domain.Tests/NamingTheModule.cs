using Payments.Domain.Shared;

namespace Payments.Domain.Tests;

public sealed class NamingTheModule
{
    [Fact]
    public void The_module_name_is_a_lowercase_kebab_case_word_that_routes_and_keys_can_use()
    {
        Assert.Matches("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", PaymentsNames.Module);
    }

    [Fact]
    public void The_schema_is_the_module_name_in_camelCase()
    {
        var camelCase = string.Concat(PaymentsNames.Module.Split('-').Select((part, index) =>
            index == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..]));

        Assert.Equal(PaymentsNames.Schema, camelCase);
    }
}
