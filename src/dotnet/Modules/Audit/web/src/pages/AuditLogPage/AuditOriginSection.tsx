import { useTranslation } from '@moderato-dev/i18n';
import { useRuntimeConfig } from '@moderato-dev/shell';
import { DescriptionList, Link, Stack } from '@moderato-dev/ui-contracts/components';
import type { AuditRecordItem } from '../../api/generated/audit/index.js';
import { auditChannels } from '../../lib/auditFilters.js';
import { traceUrlOf } from '../../lib/traceUrlOf.js';
import { useAuditText } from '../../lib/useAuditText.js';

export function AuditOriginSection({ record }: { record: AuditRecordItem }) {
  const { t } = useTranslation('audit');
  const text = useAuditText();
  const { auditTraceUrl } = useRuntimeConfig();

  const channel = auditChannels.find((value) => value === record.channel);
  const traceUrl = traceUrlOf(auditTraceUrl, record.traceId);
  const facts = [
    { term: t('column.when'), description: t('at', { at: new Date(record.occurredAt) }) },
    { term: t('column.user'), description: text.who(record) },
    {
      term: t('panel.triggeredBy'),
      description: record.triggeredByUserName ?? record.triggeredByUserId,
    },
    { term: t('panel.actingFor'), description: record.actingForUserName ?? record.actingForUserId },
    { term: t('filters.application'), description: record.application },
    { term: t('filters.channel'), description: channel && t(`channel.${channel}`) },
    { term: t('filters.unit'), description: record.unitName ?? record.unitId },
    { term: t('panel.session'), description: record.sessionId },
  ];

  return (
    <Stack>
      <DescriptionList
        items={facts.filter(({ description }) => description)}
        testId="audit-origin"
      />
      {traceUrl ? (
        <Link to={traceUrl} isExternal variant="standalone" testId="audit-trace">
          {t('panel.trace')}
        </Link>
      ) : null}
    </Stack>
  );
}
