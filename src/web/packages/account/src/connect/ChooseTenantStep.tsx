import { useTranslation } from '@moderato-dev/i18n';
import { Button, Form, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { SignInStepProps } from '../step.js';
import type { TenantQuestion } from './questions.js';

/** One connection is for one tenant: one the browser is signed in to, or another by its name in the address. */
export function ChooseTenantStep({ state, problem, isPending, onComplete }: SignInStepProps) {
  const { t } = useTranslation('account');
  const { tenants } = state.data as TenantQuestion;
  const [name, setName] = useState('');
  const [isMissing, setIsMissing] = useState(false);
  const isUnknown = problem?.code === 'authorization-server.tenant-not-found';
  return (
    <Stack gap="lg">
      <Text>{t('chooseTenant.body')}</Text>
      {tenants.length > 0 && (
        <Stack gap="sm">
          {tenants.map((tenant) => (
            <Button
              key={tenant.id}
              testId={`tenant-${tenant.id}`}
              onPress={() => {
                onComplete({ tenant: tenant.id });
              }}
            >
              {tenant.name}
            </Button>
          ))}
        </Stack>
      )}
      <Form
        aria-label={t('chooseTenant.title')}
        onSubmit={() => {
          setIsMissing(name.trim() === '');
          if (name.trim() !== '') {
            onComplete({ tenant: name.trim() });
          }
        }}
      >
        <TextField
          name="organization"
          testId="tenant-name"
          label={t(tenants.length > 0 ? 'chooseTenant.other' : 'chooseTenant.name')}
          description={t('chooseTenant.nameHelp')}
          autoComplete="off"
          isRequired
          value={name}
          onChange={setName}
          error={
            isMissing
              ? t('chooseTenant.required')
              : isUnknown
                ? t('chooseTenant.unknown')
                : undefined
          }
        />
        <Button type="submit" variant="primary" testId="tenant-next" isPending={isPending}>
          {t('identifier.next')}
        </Button>
      </Form>
    </Stack>
  );
}
