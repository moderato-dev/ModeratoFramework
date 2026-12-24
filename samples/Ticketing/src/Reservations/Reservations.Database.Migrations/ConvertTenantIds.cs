using FluentMigrator;
using Moderato.Migrations;
using Reservations.Domain.Shared;

namespace Reservations.Database.Migrations;

[Migration(2026_12_23_0002, "reservations: tenant ids become GUIDs")]
public sealed class ConvertTenantIds() : TenantIdMigration(ReservationsNames.Schema);
