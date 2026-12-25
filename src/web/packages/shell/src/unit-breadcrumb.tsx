import type { BreadcrumbLevel } from '@moderato-dev/ui-contracts';
import { Breadcrumb } from '@moderato-dev/ui-contracts/components';
import { useShell } from './context.js';
import { describeError } from './describe-error.js';
import { pageAddress, siblingBase } from './unit-path.js';
import { switchUnit } from './unit-switch.js';
import { useAuth } from './use-auth.js';
import { useCurrentUnits, useUnitOptions } from './use-unit-breadcrumb.js';

export interface UnitBreadcrumbProps {
  /** What the app calls each unit type, by its name in the path: `{ workspace: 'Workspace', project: 'Project' }`. */
  kinds: Readonly<Record<string, string>>;
  /** The name of the tenant. Default: its slug; an app without tenants shows no such level. */
  tenantName?: string;
  /** Where the tenant level leads. Default: the start page of the tenant. */
  tenantHref?: string;
  testId?: string;
}

const tenantLevel = 'tenant';

/**
 * The tenant and the units of the current path, for the header of the app. A click on a level opens the units next to it
 * that the user may see; choosing one opens the same page there, else its start page. Outside a unit: the tenant only.
 */
export function UnitBreadcrumb({
  kinds,
  tenantName,
  tenantHref,
  testId = 'units',
}: UnitBreadcrumbProps) {
  const { config, messages } = useShell();
  const { user } = useAuth();
  const { tenantBase, unitBase } = pageAddress(config, window.location.pathname);
  const units = useCurrentUnits(unitBase !== '');
  const { data, error, isLoading, openUnitType, openList } = useUnitOptions();
  const selectedId = units.find((unit) => unit.unitType === openUnitType)?.id;
  const tenant = tenantName ?? user.tenantSlug;

  const levels: BreadcrumbLevel[] = units.map((unit, level) => ({
    id: unit.unitType,
    kind: kinds[unit.unitType] ?? unit.unitType,
    label: unit.name,
    ...(unit.isArchived ? { status: messages.units.archived } : {}),
    ...(unit.hasList
      ? {}
      : {
          href: `${tenantBase}${siblingBase(config.unitPaths ?? [], unitBase, level, unit.slug)}/`,
        }),
  }));
  if (tenant) {
    levels.unshift({
      id: tenantLevel,
      kind: messages.units.tenant,
      label: tenant,
      href: tenantHref ?? `${tenantBase}/`,
    });
  }
  if (levels.length === 0) {
    return null;
  }

  const jump = (unitType: string, id: string) => {
    const chosen = data?.items.find((unit) => unit.id === id);
    const level = units.findIndex((unit) => unit.unitType === unitType);
    if (!chosen || level < 0) {
      return;
    }
    // Now, not when this rendered: the user may be on another page of the unit since.
    const { page } = pageAddress(config, window.location.pathname);
    const base = tenantBase + siblingBase(config.unitPaths ?? [], unitBase, level, chosen.slug);
    switchUnit({ page: `${base}${page}`, start: `${base}/` });
  };
  return (
    <Breadcrumb
      testId={testId}
      levels={levels}
      options={data?.items.map((unit) => ({ id: unit.id, label: unit.name })) ?? []}
      isLoading={isLoading}
      hasMore={data?.hasMore ?? false}
      onSearch={openList}
      onSelect={jump}
      {...(selectedId ? { selectedId } : {})}
      {...(error ? { error: describeError(error, messages) } : {})}
    />
  );
}
