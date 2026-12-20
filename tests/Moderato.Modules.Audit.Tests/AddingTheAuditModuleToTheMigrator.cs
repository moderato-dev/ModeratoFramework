using Moderato.Migrations;

namespace Moderato.Modules.Audit.Tests;

public sealed class AddingTheAuditModuleToTheMigrator
{
    [Fact]
    public void The_audit_module_migrates_in_the_Audit_database() =>
        Assert.Equal(["Audit"], new MigratorBuilder().AddAudit().Steps.Select(step => step.ConnectionStringName));
}
