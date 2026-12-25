import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';
import {
  McpClientPolicy,
  type ChangeMcpClientSettingsRequest,
  type McpClientSettingsResponse,
} from '../../api/generated/authorization-server/index.js';

const maxLineLength = 100;

const linesOf = (text: string) =>
  text
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean);

const areClientIds = (text: string) =>
  linesOf(text).every((line) => line.length <= maxLineLength && !/\s/.test(line));

export const mcpClientsSchema = (t: Translation<'authorization-server'>['t']) => {
  const clientIds = z.string().check(z.refine(areClientIds, t('settings.clientId')));
  return z.object({
    policy: z.enum(McpClientPolicy),
    verifiedClients: clientIds,
    namedClients: clientIds,
  });
};

export type McpClientsValues = z.infer<ReturnType<typeof mcpClientsSchema>>;

export const valuesOf = (settings: McpClientSettingsResponse): McpClientsValues => ({
  policy: settings.policy,
  verifiedClients: settings.verifiedClients.join('\n'),
  namedClients: settings.namedClients.join('\n'),
});

/** What to save at this level: a field that follows the level above and did not change keeps following it. */
export function changeOf(
  values: McpClientsValues,
  settings: McpClientSettingsResponse,
  level: 'Tenant' | 'Platform',
): ChangeMcpClientSettingsRequest {
  const before = valuesOf(settings);
  const isOwn = (field: keyof McpClientsValues) =>
    settings[`${field}Origin`].setIn === level || values[field] !== before[field];
  return {
    policy: isOwn('policy') ? values.policy : null,
    verifiedClients: isOwn('verifiedClients') ? linesOf(values.verifiedClients) : null,
    namedClients: isOwn('namedClients') ? linesOf(values.namedClients) : null,
  };
}
