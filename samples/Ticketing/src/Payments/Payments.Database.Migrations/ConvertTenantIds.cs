using FluentMigrator;
using Moderato.Migrations;
using Payments.Domain.Shared;

namespace Payments.Database.Migrations;

[Migration(2026_12_23_0002, "payments: tenant ids become GUIDs")]
public sealed class ConvertTenantIds() : TenantIdMigration(PaymentsNames.Schema);
