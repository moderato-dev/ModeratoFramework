import { defineFeature, type AdminPart } from '@moderato-dev/shell';
import { applicationsPermissions } from './lib/applicationsPermissions.js';
import { applicationsRoute, platformApplicationsRoute } from './routes.js';

export { applicationsMessages } from './i18n.js';
export { connectedApplicationsSection, personalKeysSection } from './account/index.js';
export { mcpClientsSettingsSection, platformMcpClientsSettingsSection } from './settings/index.js';

/** For `adminArea([...])`: the applications that work as users of the organisation. */
export const applicationsAdminPart: AdminPart = {
  id: 'applications',
  label: 'Applications',
  labelKey: 'title',
  namespace: 'authorization-server',
  description: {
    label: 'The programs and AI products that work as a user of this app.',
    labelKey: 'description',
  },
  to: '/applications',
  permission: applicationsPermissions.read,
};

/** `/applications`, for the admins of an organisation: the applications, connections and personal keys of its users. */
export const applicationsFeature = defineFeature({
  id: 'applications',
  routes: [applicationsRoute],
  navigation: [
    {
      label: 'Applications',
      labelKey: 'title',
      namespace: 'authorization-server',
      to: '/applications',
      permission: applicationsPermissions.read,
    },
  ],
});

/** `/platform-applications`, the same of every organisation. An app without tenants uses only this one. */
export const platformApplicationsFeature = defineFeature({
  id: 'platform-applications',
  routes: [platformApplicationsRoute],
  navigation: [
    {
      label: 'Applications of the platform',
      labelKey: 'platform.title',
      namespace: 'authorization-server',
      to: '/platform-applications',
      permission: applicationsPermissions.readPlatform,
    },
  ],
});
