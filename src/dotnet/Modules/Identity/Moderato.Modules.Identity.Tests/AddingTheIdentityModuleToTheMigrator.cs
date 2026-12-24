using Moderato.Migrations;

namespace Moderato.Modules.Identity.Tests;

public sealed class AddingTheIdentityModuleToTheMigrator
{
    [Fact]
    public void The_identity_module_migrates_in_the_Identity_database() =>
        Assert.Equal(
            ["Identity"],
            new MigratorBuilder().AddIdentity(hasUsersPerTenant: false).Steps.Select(
                step => step.ConnectionStringName));
}
