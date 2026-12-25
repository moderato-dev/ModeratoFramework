import { usePermission } from '@moderato-dev/shell';
import {
  changeMcpClientSettingsMutation,
  changePlatformMcpClientSettingsMutation,
  endConnection,
  endConnectionsMutation,
  endOwnConnection,
  endPlatformConnection,
  endPlatformConnectionsMutation,
  getMcpClientSettingsQuery,
  getPlatformMcpClientSettingsQuery,
  listApplicationsQuery,
  listConnectionsQuery,
  listPersonalKeysQuery,
  listPlatformApplicationsQuery,
  listPlatformConnectionsQuery,
  listPlatformPersonalKeysQuery,
  revokeOwnPersonalKey,
  revokePersonalKey,
  revokePlatformPersonalKey,
} from '../api/generated/authorization-server/index.js';
import { applicationsPermissions } from './applicationsPermissions.js';

/** Whose applications an admin manages: those of the own organisation, or of the whole platform. */
export type AdminReach = 'tenant' | 'platform';

/** Also the user, on the account page. */
export type Reach = AdminReach | 'own';

export const endConnectionOf = {
  own: endOwnConnection,
  tenant: endConnection,
  platform: endPlatformConnection,
};

export const revokeKeyOf = {
  own: revokeOwnPersonalKey,
  tenant: revokePersonalKey,
  platform: revokePlatformPersonalKey,
};

export const adminApi = {
  tenant: {
    applications: listApplicationsQuery,
    connections: listConnectionsQuery,
    personalKeys: listPersonalKeysQuery,
    endAll: endConnectionsMutation,
    settings: getMcpClientSettingsQuery,
    changeSettings: changeMcpClientSettingsMutation,
    endPermission: applicationsPermissions.end,
    settingsPermission: applicationsPermissions.settingsTenant,
    settingSource: 'Tenant',
  },
  platform: {
    applications: listPlatformApplicationsQuery,
    connections: listPlatformConnectionsQuery,
    personalKeys: listPlatformPersonalKeysQuery,
    endAll: endPlatformConnectionsMutation,
    settings: getPlatformMcpClientSettingsQuery,
    changeSettings: changePlatformMcpClientSettingsMutation,
    endPermission: applicationsPermissions.endPlatform,
    settingsPermission: applicationsPermissions.settingsPlatform,
    settingSource: 'Platform',
  },
} as const;

/** Whether the signed-in user may end connections and keys here; their own always. */
export function useCanEnd(reach: Reach): boolean {
  const isGranted = usePermission(
    adminApi[reach === 'platform' ? 'platform' : 'tenant'].endPermission,
  );
  return reach === 'own' || isGranted;
}
