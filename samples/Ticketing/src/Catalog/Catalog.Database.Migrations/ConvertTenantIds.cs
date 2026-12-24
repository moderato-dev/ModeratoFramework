using FluentMigrator;
using Moderato.Migrations;
using Catalog.Domain.Shared;

namespace Catalog.Database.Migrations;

[Migration(2026_12_23_0002, "catalog: tenant ids become GUIDs")]
public sealed class ConvertTenantIds() : TenantIdMigration(CatalogNames.Schema);
