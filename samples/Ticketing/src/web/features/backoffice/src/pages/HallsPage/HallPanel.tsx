import { useTranslation } from '@moderato-dev/i18n';
import type { SidePanelState } from '@moderato-dev/shell';
import { SidePanel, Spinner, Tree } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getHallQuery } from '@ticketing/api/catalog';
import { useMemo, type ReactNode } from 'react';
import { seatingOf } from './seatingOf.js';

export function HallPanel({ hall, main }: { hall: SidePanelState; main: ReactNode }) {
  const { t } = useTranslation('backoffice');
  const { data } = useQuery({ ...getHallQuery(hall.id ?? ''), enabled: hall.id !== undefined });
  const nodes = useMemo(() => seatingOf(data?.zones ?? []), [data]);
  const seating = t('halls.seating');
  return (
    <SidePanel {...hall.panel} title={data?.name ?? seating} main={main} testId="hall-panel">
      {data ? (
        <Tree aria-label={seating} nodes={nodes} testId="hall-seating" />
      ) : (
        <Spinner label={t('halls.seating.loading')} />
      )}
    </SidePanel>
  );
}
