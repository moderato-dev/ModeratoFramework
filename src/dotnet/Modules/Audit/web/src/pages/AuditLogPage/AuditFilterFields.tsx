import { useTranslation } from '@moderato-dev/i18n';
import { usePermissions } from '@moderato-dev/shell';
import { DateTimeField, Select, TextField } from '@moderato-dev/ui-contracts/components';
import {
  auditCategories,
  auditChannels,
  type AuditCategory,
  type AuditChannel,
  type AuditFilters,
} from '../../lib/auditFilters.js';
import { auditedModulesOf } from '../../lib/auditRights.js';

interface AuditFilterFieldsProps {
  filters: AuditFilters;
  onChange: (patch: AuditFilters) => void;
}

const textFilters = ['userId', 'application', 'entityType', 'entityId'] as const;

export function AuditFilterFields({ filters, onChange }: AuditFilterFieldsProps) {
  const { t } = useTranslation('audit');
  const granted = usePermissions();

  const modules = granted === 'all' ? [] : auditedModulesOf(granted);

  return (
    <>
      <DateTimeField
        name="occurredFrom"
        label={t('filters.from')}
        value={filters.occurredFrom ?? null}
        onChange={(value) => {
          onChange({ occurredFrom: value ?? undefined });
        }}
        testId="audit-from"
      />
      <DateTimeField
        name="occurredBefore"
        label={t('filters.before')}
        value={filters.occurredBefore ?? null}
        onChange={(value) => {
          onChange({ occurredBefore: value ?? undefined });
        }}
        testId="audit-before"
      />
      {modules.length > 1 ? (
        <Select
          name="module"
          label={t('filters.module')}
          placeholder={t('any')}
          options={modules.map((module) => ({ value: module, label: module }))}
          value={filters.module ?? null}
          onChange={(module) => {
            onChange({ module: module ?? undefined });
          }}
          testId="audit-module"
        />
      ) : null}
      <Select
        name="category"
        label={t('filters.category')}
        placeholder={t('any')}
        options={auditCategories.map((value) => ({ value, label: t(`category.${value}`) }))}
        value={filters.category ?? null}
        onChange={(category) => {
          onChange({ category: (category as AuditCategory | null) ?? undefined });
        }}
        testId="audit-category"
      />
      <Select
        name="channel"
        label={t('filters.channel')}
        placeholder={t('any')}
        options={auditChannels.map((value) => ({ value, label: t(`channel.${value}`) }))}
        value={filters.channel ?? null}
        onChange={(channel) => {
          onChange({ channel: (channel as AuditChannel | null) ?? undefined });
        }}
        testId="audit-channel"
      />
      {textFilters.map((name) => (
        <TextField
          key={name}
          name={name}
          label={t(`filters.${name}`)}
          value={filters[name] ?? ''}
          onChange={(value) => {
            onChange({ [name]: value || undefined });
          }}
          testId={`audit-${name}`}
        />
      ))}
    </>
  );
}
