import { defineFeature, type AdminPart } from '@moderato-dev/shell';
import { templateTextsPermissions } from './lib/templateTextsPermissions.js';
import {
  templateTextRoute,
  templateTextsRoute,
  platformTemplateTextRoute,
  platformTemplateTextsRoute,
} from './routes.js';

export { notificationTemplatesMessages } from './i18n.js';

/** For `adminArea([...])`: the notifications whose text the admins of an organisation may change. */
export const notificationTemplatesAdminPart: AdminPart = {
  id: 'notification-templates',
  label: 'Notification texts',
  labelKey: 'title',
  namespace: 'notification-templates',
  description: {
    label: 'The notifications this app sends, and their texts.',
    labelKey: 'description',
  },
  to: '/notification-templates',
  permission: templateTextsPermissions.manage,
};

/** `/notification-templates`, for the admins of an organisation: a changed text counts for its own notifications. */
export const notificationTemplatesFeature = defineFeature({
  id: 'notification-templates',
  routes: [templateTextsRoute, templateTextRoute],
  navigation: [
    {
      label: 'Notification texts',
      labelKey: 'title',
      namespace: 'notification-templates',
      to: '/notification-templates',
      permission: templateTextsPermissions.manage,
    },
  ],
});

/** `/platform-notification-templates`, for every organisation. An app without tenants uses only this one. */
export const platformNotificationTemplatesFeature = defineFeature({
  id: 'platform-notification-templates',
  routes: [platformTemplateTextsRoute, platformTemplateTextRoute],
  navigation: [
    {
      label: 'Notification texts of the platform',
      labelKey: 'platform.title',
      namespace: 'notification-templates',
      to: '/platform-notification-templates',
      permission: templateTextsPermissions.managePlatform,
    },
  ],
});
