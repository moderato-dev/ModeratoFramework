using FluentMigrator;
using Moderato.Migrations;
using Catalog.Domain.Shared;

namespace Catalog.Database.Migrations.Migrations;

[Migration(2026_12_23_0002, "catalog: tenant ids become GUIDs")]
public sealed class M_20261223_0002_ConvertTenantIds() : TenantIdMigration(CatalogNames.Module);
