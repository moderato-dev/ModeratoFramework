using Moderato.Testing.Architecture;

namespace Ticketing.ConventionTests;

public sealed class KeepingEachModuleTogether
{
    [Fact]
    public void Every_project_and_test_of_a_module_lies_in_its_folder() =>
        FrameworkConventions.ModulesKeepTheirProjectsTogether(AppRootLocation.AppRoot());
}
