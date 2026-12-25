import { lazyPage, type SettingsSection } from '@moderato-dev/shell';
import { applicationsPermissions } from '../lib/applicationsPermissions.js';

const section = {
  id: 'ai-products',
  label: 'AI products',
  labelKey: 'settings.title',
  namespace: 'authorization-server',
  description: { label: 'Which AI products may connect', labelKey: 'settings.description' },
};

/** For `tenantSettings([...])`: which AI products may connect to the organisation. */
export const mcpClientsSettingsSection: SettingsSection = {
  ...section,
  permission: applicationsPermissions.settingsTenant,
  component: lazyPage(
    () => import('./McpClientsSection/McpClientsSection.js'),
    'McpClientsSection',
  ),
};

/** For `platformSettings([...])`: the same for every organisation, and for an app without tenants. */
export const platformMcpClientsSettingsSection: SettingsSection = {
  ...section,
  permission: applicationsPermissions.settingsPlatform,
  component: lazyPage(
    () => import('./McpClientsSection/PlatformMcpClientsSection.js'),
    'PlatformMcpClientsSection',
  ),
};
