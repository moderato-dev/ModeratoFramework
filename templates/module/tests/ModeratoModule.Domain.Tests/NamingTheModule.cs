using ModeratoModule.Domain.Shared;

namespace ModeratoModule.Domain.Tests;

public sealed class NamingTheModule
{
    [Fact]
    public void The_module_name_is_a_lowercase_kebab_case_word_that_routes_and_keys_can_use()
    {
        Assert.Matches("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", ModeratoModuleNames.Module);
    }

    [Fact]
    public void The_schema_is_the_module_name_in_camelCase()
    {
        var camelCase = string.Concat(ModeratoModuleNames.Module.Split('-').Select((part, index) =>
            index == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..]));

        Assert.Equal(ModeratoModuleNames.Schema, camelCase);
    }
}
