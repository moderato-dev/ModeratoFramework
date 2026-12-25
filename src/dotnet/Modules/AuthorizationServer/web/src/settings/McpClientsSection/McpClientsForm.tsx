import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
  useSettingChoice,
  useSettingField,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Form, RadioGroup, Stack, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import {
  authorizationServerQueries,
  McpClientPolicy,
  type ChangeMcpClientSettingsRequest,
  type McpClientSettingsResponse,
} from '../../api/generated/authorization-server/index.js';
import { adminApi, type AdminReach } from '../../lib/reach.js';
import { McpClientsActions } from './McpClientsActions.js';
import { changeOf, mcpClientsSchema, valuesOf } from './mcpClientsSchema.js';

interface McpClientsFormProps {
  reach: AdminReach;
  settings: McpClientSettingsResponse;
}

export function McpClientsForm({ reach, settings }: McpClientsFormProps) {
  const { t } = useTranslation('authorization-server');
  const setting = useSettingField();
  const choice = useSettingChoice();
  const { changeSettings, settingSource } = adminApi[reach];
  const save = useApiMutation(changeSettings(), {
    invalidates: [authorizationServerQueries.all()],
  });
  const serverErrors = useFieldErrors(save.error);
  const schema = useMemo(() => mcpClientsSchema(t), [t]);
  const form = useForm({
    defaultValues: valuesOf(settings),
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      change(changeOf(value, settings, settingSource));
    },
  });

  // The saved settings are loaded again before `onSuccess`: they are the new original values.
  const change = (request: ChangeMcpClientSettingsRequest) => {
    save.mutate(request, {
      onSuccess: () => {
        form.reset();
      },
    });
  };

  return (
    <Form
      aria-label={t('settings.title')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={save.error} testId="mcp-clients-problem" />
          <FormErrorSummary form={form} title={t('settings.title')} />
        </>
      }
    >
      <Stack gap="md">
        {reach === 'tenant' ? <Text tone="muted">{t('settings.tenantHelp')}</Text> : null}
        <form.Field name="policy">
          {(field) => (
            <RadioGroup
              {...bindField<string | null>(field, serverErrors)}
              {...choice(settings.policyOrigin)}
              label={t('settings.policy')}
              options={Object.values(McpClientPolicy).map((value) => ({
                value,
                label: t(`settings.policy.${value}`),
              }))}
              testId="mcp-clients-policy"
            />
          )}
        </form.Field>
        <form.Field name="verifiedClients">
          {(field) => (
            <TextField
              {...bindField(field, serverErrors)}
              {...setting(settings.verifiedClientsOrigin, t('settings.verifiedHelp'))}
              label={t('settings.verified')}
              rows={4}
              testId="mcp-clients-verified"
            />
          )}
        </form.Field>
        <form.Field name="namedClients">
          {(field) => (
            <TextField
              {...bindField(field, serverErrors)}
              {...setting(settings.namedClientsOrigin, t('settings.namedHelp'))}
              label={t('settings.named')}
              rows={3}
              testId="mcp-clients-named"
            />
          )}
        </form.Field>
        <form.Subscribe selector={(state) => state}>
          {() => (
            <McpClientsActions
              form={form}
              settings={settings}
              level={settingSource}
              isPending={save.isPending}
              onReset={() => {
                change({ policy: null, verifiedClients: null, namedClients: null });
              }}
            />
          )}
        </form.Subscribe>
      </Stack>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}
