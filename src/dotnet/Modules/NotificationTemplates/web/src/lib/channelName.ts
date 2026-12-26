import type { Translation } from '@moderato-dev/i18n';

/** The channel as the admin reads it; a channel of the app itself shows its key. */
export function channelName(
  t: Translation<'notification-templates'>['t'],
  channel: string,
): string {
  switch (channel) {
    case 'inbox':
      return t('channel.inbox');
    case 'mail':
      return t('channel.mail');
    case 'push':
      return t('channel.push');
    default:
      return channel;
  }
}
