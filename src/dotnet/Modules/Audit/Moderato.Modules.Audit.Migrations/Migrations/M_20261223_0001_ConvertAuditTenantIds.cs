using FluentMigrator;
using Moderato.Migrations;

namespace Moderato.Modules.Audit.Migrations.Migrations;

/// <summary>
/// The tenant id of the stored records and waiting messages becomes a GUID (<see cref="TenantIdMigration"/>). Public
/// only because FluentMigrator finds exported migrations.
/// </summary>
[Migration(2026_12_23_0001, "audit: tenant ids become GUIDs")]
public sealed class M_20261223_0001_ConvertAuditTenantIds() : TenantIdMigration(AuditMigrations.Schema);
