import { useTranslation } from '@moderato-dev/i18n';
import { DateTimeField, Select, TextField } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import {
  auditCategories,
  auditChannels,
  type AuditCategory,
  type AuditChannel,
  type AuditFilters,
} from '../../lib/auditFilters.js';
import { getAccess, suggestUnits, suggestUsers } from '../../queries.js';
import { AuditLookupField } from './AuditLookupField.js';

interface AuditFilterFieldsProps {
  filters: AuditFilters;
  onChange: (patch: AuditFilters) => void;
}

const textFilters = ['userId', 'systemActor', 'application', 'entityType', 'entityId'] as const;

export function AuditFilterFields({ filters, onChange }: AuditFilterFieldsProps) {
  const { t } = useTranslation('audit');
  const { data: access } = useQuery(getAccess());

  const modules = access?.modules ?? [];
  const hasUserNames = access?.hasUserNames === true;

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
      {access?.hasUnits ? (
        <AuditLookupField
          name="unitId"
          label={t('filters.unit')}
          suggest={suggestUnits}
          value={filters.unitId}
          onChange={(unitId) => {
            onChange({ unitId });
          }}
        />
      ) : null}
      {hasUserNames ? (
        <AuditLookupField
          name="userId"
          label={t('filters.user')}
          suggest={suggestUsers}
          value={filters.userId}
          onChange={(userId) => {
            onChange({ userId });
          }}
        />
      ) : null}
      {textFilters
        .filter((name) => name !== 'userId' || !hasUserNames)
        .map((name) => (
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
