import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, NumberField, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import {
  authorizationServerQueries,
  createOwnPersonalKey,
  duplicateOwnPersonalKey,
  getOwnPersonalKeyOptionsQuery,
  type CreatedPersonalKeyResponse,
  type PersonalKeyItem,
} from '../api/generated/authorization-server/index.js';
import { PersonalKeyFields } from './PersonalKeyFields.js';

const MILLISECONDS_PER_DAY = 86_400_000;
const DEFAULT_DAYS = 90;

interface PersonalKeyDialogProps {
  /** The key to copy; none: a new key. */
  source?: PersonalKeyItem;
  onClose: () => void;
}

/** Makes or duplicates an own key, with the choice of units; the secret shows once, after it. */
export function PersonalKeyDialog({ source, onClose }: PersonalKeyDialogProps) {
  const { t } = useTranslation('authorization-server');
  const { data: options } = useQuery(getOwnPersonalKeyOptionsQuery());
  const [name, setName] = useState('');
  const [groups, setGroups] = useState<ReadonlySet<string>>(new Set());
  const [units, setUnits] = useState<ReadonlySet<string>>(new Set());
  const [days, setDays] = useState<number | null>(null);
  const [created, setCreated] = useState<CreatedPersonalKeyResponse | null>(null);
  const save = useApiMutation(
    ({ days: lifetime }: { days: number }, init): Promise<CreatedPersonalKeyResponse> => {
      const expiresAt = new Date(Date.now() + lifetime * MILLISECONDS_PER_DAY).toISOString();
      return source
        ? duplicateOwnPersonalKey(source.personalKeyId, { expiresAt }, init)
        : createOwnPersonalKey(
            {
              name,
              expiresAt,
              permissionGroups: [...groups],
              unitIds: [...units],
            },
            init,
          );
    },
    { invalidates: [authorizationServerQueries.all()] },
  );
  const longest = options?.maximumLifetimeDays ?? DEFAULT_DAYS;
  const lifetime = days ?? Math.min(DEFAULT_DAYS, longest);
  const title = source ? t('keys.duplicateNamed', { name: source.name }) : t('keys.new');
  const canSave = source ? true : name.trim() !== '' && groups.size > 0;
  return (
    <Dialog
      isOpen
      testId="personal-key-dialog"
      title={created ? t('keys.created') : title}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        created ? (
          <Button testId="personal-key-done" onPress={onClose}>
            {t('keys.done')}
          </Button>
        ) : (
          <>
            <Button variant="secondary" testId="personal-key-cancel" onPress={onClose}>
              {t('cancel')}
            </Button>
            <Button
              testId="personal-key-save"
              isPending={save.isPending}
              isDisabled={!canSave || !options}
              onPress={() => {
                save.mutate({ days: lifetime }, { onSuccess: setCreated });
              }}
            >
              {source ? t('keys.duplicate') : t('keys.create')}
            </Button>
          </>
        )
      }
    >
      {created ? (
        <Stack gap="md">
          <Text>{t('keys.secretOnce')}</Text>
          <Text testId="new-key-secret">{created.secret}</Text>
        </Stack>
      ) : (
        <Stack gap="md">
          <FormProblem error={save.error} testId="personal-key-problem" />
          {source ? (
            <Text>{t('keys.duplicateHelp')}</Text>
          ) : (
            <PersonalKeyFields
              options={options}
              name={name}
              onName={setName}
              groups={groups}
              onGroups={setGroups}
              units={units}
              onUnits={setUnits}
            />
          )}
          <NumberField
            name="days"
            label={t('keys.days')}
            value={lifetime}
            onChange={setDays}
            minValue={1}
            maxValue={longest}
            testId="personal-key-days"
          />
        </Stack>
      )}
    </Dialog>
  );
}
