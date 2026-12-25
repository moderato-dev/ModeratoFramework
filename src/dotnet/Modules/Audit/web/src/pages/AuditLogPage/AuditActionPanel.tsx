import { useTranslation } from '@moderato-dev/i18n';
import { ProblemView, type SidePanelState } from '@moderato-dev/shell';
import { SidePanel, Spinner, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { useAuditText } from '../../lib/useAuditText.js';
import { getAuditAction } from '../../queries.js';
import { AuditChangesSection } from './AuditChangesSection.js';
import { AuditOriginSection } from './AuditOriginSection.js';
import { AuditScopeTreeSection } from './AuditScopeTreeSection.js';

export function AuditActionPanel({ action, main }: { action: SidePanelState; main: ReactNode }) {
  const { t } = useTranslation('audit');
  const text = useAuditText();
  const { data, error } = useQuery({
    ...getAuditAction(action.id ?? ''),
    enabled: action.id !== undefined,
  });

  const records = data?.records.filter(({ scopeId }) => scopeId === action.id) ?? [];
  const [first] = records;

  return (
    <SidePanel
      {...action.panel}
      title={first ? text.action(first) : t('panel.title')}
      main={main}
      testId="audit-action"
    >
      {error ? <ProblemView error={error} /> : null}
      {data || error ? null : <Spinner label={t('panel.loading')} />}
      {data && !first ? <Text testId="audit-not-found">{t('panel.notFound')}</Text> : null}
      {data && first ? (
        <Stack gap="lg">
          <AuditOriginSection record={first} />
          {records.map((record) => (
            <AuditChangesSection key={record.recordId} record={record} />
          ))}
          <AuditScopeTreeSection tree={data} selectedId={first.scopeId} onSelect={action.open} />
        </Stack>
      ) : null}
    </SidePanel>
  );
}
