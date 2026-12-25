import {
  changeMailTextMutation,
  changePlatformMailTextMutation,
  getMailTextQuery,
  getPlatformMailTextQuery,
  listMailTextVersionsQuery,
  listMailTextsQuery,
  listPlatformMailTextVersionsQuery,
  listPlatformMailTextsQuery,
  previewMailTextMutation,
  previewPlatformMailTextMutation,
  resetMailTextMutation,
  resetPlatformMailTextMutation,
  sendPlatformTestMailMutation,
  sendTestMailMutation,
} from '../api/generated/mail-templates/index.js';

/** For whom an admin changes the texts: the own organisation, or every organisation of the platform. */
export type Reach = 'tenant' | 'platform';

export const mailTextsApi = {
  tenant: {
    path: '/mail-templates',
    origin: 'Tenant',
    list: listMailTextsQuery,
    get: getMailTextQuery,
    versions: listMailTextVersionsQuery,
    change: changeMailTextMutation,
    reset: resetMailTextMutation,
    preview: previewMailTextMutation,
    sendTest: sendTestMailMutation,
  },
  platform: {
    path: '/platform-mail-templates',
    origin: 'Platform',
    list: listPlatformMailTextsQuery,
    get: getPlatformMailTextQuery,
    versions: listPlatformMailTextVersionsQuery,
    change: changePlatformMailTextMutation,
    reset: resetPlatformMailTextMutation,
    preview: previewPlatformMailTextMutation,
    sendTest: sendPlatformTestMailMutation,
  },
} as const;

/** The language is last: a server answers 404 for a last part with a dot in it, as a mail type has. */
export const mailTextPath = (reach: Reach, mailType: string, language: string) =>
  `${mailTextsApi[reach].path}/${encodeURIComponent(mailType)}/${encodeURIComponent(language)}`;
