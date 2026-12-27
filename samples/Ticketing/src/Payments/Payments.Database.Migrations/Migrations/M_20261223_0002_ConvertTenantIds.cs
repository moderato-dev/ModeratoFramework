using FluentMigrator;
using Moderato.Migrations;
using Payments.Domain.Shared;

namespace Payments.Database.Migrations.Migrations;

[Migration(2026_12_23_0002, "payments: tenant ids become GUIDs")]
public sealed class M_20261223_0002_ConvertTenantIds() : TenantIdMigration(PaymentsNames.Module);
