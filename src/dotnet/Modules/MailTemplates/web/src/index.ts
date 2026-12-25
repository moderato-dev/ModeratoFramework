import { defineFeature, type AdminPart } from '@moderato-dev/shell';
import { mailTextsPermissions } from './lib/mailTextsPermissions.js';
import {
  mailTextRoute,
  mailTextsRoute,
  platformMailTextRoute,
  platformMailTextsRoute,
} from './routes.js';

export { mailTemplatesMessages } from './i18n.js';

/** For `adminArea([...])`: the mails whose text the admins of an organisation may change. */
export const mailTemplatesAdminPart: AdminPart = {
  id: 'mail-templates',
  label: 'Mail texts',
  labelKey: 'title',
  namespace: 'mail-templates',
  description: { label: 'The mails this app sends, and their texts.', labelKey: 'description' },
  to: '/mail-templates',
  permission: mailTextsPermissions.manage,
};

/** `/mail-templates`, for the admins of an organisation: a changed text counts for its own mails. */
export const mailTemplatesFeature = defineFeature({
  id: 'mail-templates',
  routes: [mailTextsRoute, mailTextRoute],
  navigation: [
    {
      label: 'Mail texts',
      labelKey: 'title',
      namespace: 'mail-templates',
      to: '/mail-templates',
      permission: mailTextsPermissions.manage,
    },
  ],
});

/** `/platform-mail-templates`, for every organisation. An app without tenants uses only this one. */
export const platformMailTemplatesFeature = defineFeature({
  id: 'platform-mail-templates',
  routes: [platformMailTextsRoute, platformMailTextRoute],
  navigation: [
    {
      label: 'Mail texts of the platform',
      labelKey: 'platform.title',
      namespace: 'mail-templates',
      to: '/platform-mail-templates',
      permission: mailTextsPermissions.managePlatform,
    },
  ],
});
