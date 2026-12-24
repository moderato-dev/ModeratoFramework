import { useMessageKeyFormatter, useTranslation } from '@moderato-dev/i18n';
import type { AuditRecordItem, AuditWireValue } from '../api/generated/audit/index.js';

type Described = Pick<AuditRecordItem, 'scopeKey' | 'scopeParameters'>;
type DoneBy = Pick<AuditRecordItem, 'userId' | 'userName' | 'systemActor'>;
type AboutRecord = Pick<AuditRecordItem, 'entityType' | 'entityId'>;

type ActorKind = 'job' | 'handler' | 'integration';
const systemActorName = /^(?:system:)?(job|handler|integration):(.+)$/;

const plain = ({ kind, value }: AuditWireValue): string | number | boolean => {
  if (kind === 'wholeNumber' || kind === 'number') {
    return Number(value);
  }
  return kind === 'flag' ? value === 'true' : value;
};

/**
 * Audit keys as text, from the app's translations: `audit.orders.placed` for an action, `audit.entity.order` for a type
 * of record, `audit.field.order.lines.quantity` for a field. Without a translation the key itself is shown.
 */
export function useAuditText() {
  const { t } = useTranslation('audit');
  const format = useMessageKeyFormatter();

  const entity = (entityType: string): string => format(`audit.entity.${entityType}`) ?? entityType;

  return {
    action: ({ scopeKey, scopeParameters }: Described): string =>
      format(
        scopeKey,
        Object.fromEntries(
          Object.entries(scopeParameters).map(([name, value]) => [name, plain(value)]),
        ),
      ) ?? scopeKey,
    entity,
    who: ({ userId, userName, systemActor }: DoneBy): string => {
      const [, kind, name] = systemActorName.exec(systemActor ?? '') ?? [];
      return (
        userName ??
        userId ??
        (kind && name ? t(`actor.${kind as ActorKind}`, { name }) : t('system'))
      );
    },
    record: ({ entityType, entityId }: AboutRecord): string =>
      entityType ? t('record', { type: entity(entityType), id: entityId ?? '' }) : '',
    field: (entityType: string | null | undefined, field: string): string =>
      format(`audit.field.${entityType ?? ''}.${field}`) ?? field,
    value: (wire: AuditWireValue | null | undefined): string => {
      if (!wire) {
        return t('field.empty');
      }
      switch (wire.kind) {
        case 'wholeNumber':
        case 'number':
          return t('value.number', { value: Number(wire.value) });
        case 'flag':
          return wire.value === 'true' ? t('value.yes') : t('value.no');
        case 'timestamp':
          return t('at', { at: new Date(wire.value) });
        case 'date':
          return t('value.date', { value: new Date(`${wire.value}T00:00`) });
        default:
          return wire.value;
      }
    },
  };
}
