import {
  changeNotificationTextMutation,
  changePlatformNotificationTextMutation,
  getNotificationTextQuery,
  getPlatformNotificationTextQuery,
  listNotificationTextsQuery,
  listNotificationTextVersionsQuery,
  listPlatformNotificationTextsQuery,
  listPlatformNotificationTextVersionsQuery,
  previewNotificationTextMutation,
  previewPlatformNotificationTextMutation,
  resetNotificationTextMutation,
  resetPlatformNotificationTextMutation,
} from '../api/generated/notification-templates/index.js';

/** For whom an admin changes the texts: the own organisation, or every organisation of the platform. */
export type Reach = 'tenant' | 'platform';

export const templateTextsApi = {
  tenant: {
    path: '/notification-templates',
    origin: 'Tenant',
    list: listNotificationTextsQuery,
    get: getNotificationTextQuery,
    versions: listNotificationTextVersionsQuery,
    change: changeNotificationTextMutation,
    reset: resetNotificationTextMutation,
    preview: previewNotificationTextMutation,
  },
  platform: {
    path: '/platform-notification-templates',
    origin: 'Platform',
    list: listPlatformNotificationTextsQuery,
    get: getPlatformNotificationTextQuery,
    versions: listPlatformNotificationTextVersionsQuery,
    change: changePlatformNotificationTextMutation,
    reset: resetPlatformNotificationTextMutation,
    preview: previewPlatformNotificationTextMutation,
  },
} as const;

/** The language is last: a server answers 404 for a last part with a dot in it, as a type key has. */
export const templateTextPath = (
  reach: Reach,
  typeKey: string,
  channel: string,
  language: string,
) =>
  `${templateTextsApi[reach].path}/${encodeURIComponent(typeKey)}/${encodeURIComponent(channel)}/${encodeURIComponent(language)}`;
