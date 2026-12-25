import { tooManyRequestsTexts } from '@moderato-dev/i18n';

/** The shell's own texts (i18n namespace `shell`, ICU), English. `nl.ts` translates every key; an app overrides one with `messages.shell`. */
export const en = {
  loading: 'Loading…',
  'error.title': 'Something went wrong',
  'error.retry': 'Try again',
  'error.reference': 'Reference: {traceId}',
  'error.network': 'The server cannot be reached. Check your connection.',
  'error.server': 'The server could not handle the request. Try again later.',
  'error.forbidden': 'You do not have access to this.',
  'error.notFound': 'This item does not exist (anymore).',
  'error.unexpected': 'An unexpected error occurred.',
  'error.invalid': 'Some of the data was not accepted. Check the form and try again.',
  'error.conflict': 'This changed since you opened it. Reload the page and try again.',
  'error.tooManyRequests': tooManyRequestsTexts.en.unknown,
  'error.tooManyRequestsSeconds': tooManyRequestsTexts.en.seconds,
  'error.tooManyRequestsMinutes': tooManyRequestsTexts.en.minutes,
  'file.typeNotAllowed': 'This type of file is not accepted.',
  'file.tooLarge': 'This file is too large.',
  'file.empty': 'This file is empty.',
  'file.infected': 'This file contains a virus and cannot be used.',
  'file.scanFailed': 'The virus check gave no answer. Try again.',
  'unsavedChanges.title': 'Leave without saving?',
  'unsavedChanges.body': 'Your changes will be lost.',
  'unsavedChanges.stay': 'Stay',
  'unsavedChanges.leave': 'Leave',
  'pageNotFound.title': 'Page not found',
  'pageNotFound.body': 'The address does not exist.',
  'pageNotFound.home': 'Go to the start page',
  'colorScheme.label': 'Colour scheme',
  'colorScheme.system': 'System',
  'colorScheme.light': 'Light',
  'colorScheme.dark': 'Dark',
  'sessionExpired.title': 'You have been signed out',
  'sessionExpired.body':
    'Sign in again to continue. Your page stays open, so you can save your changes afterwards.',
  'sessionExpired.signIn': 'Sign in',
  'noTenant.title': 'You do not belong to an organisation yet',
  'noTenant.body':
    'Ask the administrator of your organisation to add you, or open the address of your organisation.',
  'noTenant.signOut': 'Sign out',
  /** The settings places. A platform admin reads the `setIn` and `lockedBy` texts too. */
  'settings.title': 'Settings',
  'settings.platformTitle': 'Platform settings',
  'settings.choose': 'Choose a section to see its settings.',
  'settings.setInApp': 'Default of the app.',
  'settings.setInPlatform': 'Set by the platform.',
  'settings.setInTenant': 'Set by your organisation.',
  'settings.lockedByPlatform':
    'The platform locked this setting: it is the same for every organisation.',
  'settings.lockedByTenant': 'Your organisation locked this setting: it is the same for everyone.',
  'settings.secretSet': 'A value is set and never shown. Type a new one to replace it.',
  'settings.secretNotSet': 'Not set yet.',
  'settings.secretRemoved': 'The value is removed when you save.',
  'settings.removeSecret': 'Remove the value',
  'settings.keepSecret': 'Keep the value',
  /** The breadcrumb of the units: what a screen reader calls the first level, and the state of a read-only unit. */
  'units.tenant': 'Organisation',
  'units.archived': 'Archived',
  'newVersion.title': 'A new version is available',
  'newVersion.body': 'Save your work, then refresh to use it.',
  'newVersion.missingPage': 'This page was replaced by the new version. Refresh to open it.',
  'newVersion.refresh': 'Refresh',
  'outOfDate.title': 'This page is out of date',
  'outOfDate.body': 'Copy your work and refresh.',
  /** The environment banner (ADR-0054); its title is the label (`ACC`). */
  'environment.body': 'Environment: {name}',
  /** The build-time unsupported browser page (`moderatoBrowserSupport`), followed by the supported browsers. */
  'unsupported.title': 'This browser is not supported',
  'unsupported.body': 'Use a recent version of one of these browsers:',
};

export type ShellKey = keyof typeof en;
