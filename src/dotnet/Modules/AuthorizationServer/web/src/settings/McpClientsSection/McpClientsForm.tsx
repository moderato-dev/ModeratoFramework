import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { SettingsForm, SettingField } from '@moderato-dev/shell';
import { RadioGroup, Text, TextField } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import {
  authorizationServerQueries,
  McpClientPolicy,
  type McpClientSettingsResponse,
} from '../../api/generated/authorization-server/index.js';
import { adminApi, type AdminReach } from '../../lib/reach.js';
import { changeOf, mcpClientsSchema, valuesOf } from './mcpClientsSchema.js';

interface McpClientsFormProps {
  reach: AdminReach;
  settings: McpClientSettingsResponse;
}

export function McpClientsForm({ reach, settings }: McpClientsFormProps) {
  const { t } = useTranslation('authorization-server');
  const { changeSettings, settingSource } = adminApi[reach];
  const save = useApiMutation(changeSettings(), {
    invalidates: [authorizationServerQueries.all()],
  });
  const schema = useMemo(() => mcpClientsSchema(t), [t]);

  return (
    <SettingsForm
      title={t('settings.title')}
      schema={schema}
      values={valuesOf(settings)}
      origins={{
        policy: settings.policyOrigin,
        verifiedClients: settings.verifiedClientsOrigin,
        namedClients: settings.namedClientsOrigin,
      }}
      save={save}
      toChange={(values) => changeOf(values, settings, settingSource)}
      level={settingSource}
      testId="mcp-clients"
    >
      {(form) => (
        <>
          {reach === 'tenant' ? <Text tone="muted">{t('settings.tenantHelp')}</Text> : null}
          <SettingField
            of={form}
            as={RadioGroup}
            name="policy"
            label={t('settings.policy')}
            options={Object.values(McpClientPolicy).map((value) => ({
              value,
              label: t(`settings.policy.${value}`),
            }))}
            isRequired={false}
            testId="mcp-clients-policy"
          />
          <SettingField
            of={form}
            as={TextField}
            name="verifiedClients"
            label={t('settings.verified')}
            help={t('settings.verifiedHelp')}
            rows={4}
            testId="mcp-clients-verified"
          />
          <SettingField
            of={form}
            as={TextField}
            name="namedClients"
            label={t('settings.named')}
            help={t('settings.namedHelp')}
            rows={3}
            testId="mcp-clients-named"
          />
        </>
      )}
    </SettingsForm>
  );
}
