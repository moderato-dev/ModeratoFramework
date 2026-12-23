using Moderato.Testing.Architecture;

namespace Banking.ConventionTests;

// <snippet:module-folders>
public sealed class KeepingEachModuleTogether
{
    [Fact]
    public void Every_project_and_test_of_a_module_lies_in_its_folder() =>
        FrameworkConventions.ModulesKeepTheirProjectsTogether(AppRootLocation.AppRoot());
}
// </snippet:module-folders>
