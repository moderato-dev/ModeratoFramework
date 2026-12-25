/** `PlatformPermissions` of `Moderato.Modules.Platform.Contracts`, as far as the screens ask for them. */
export const platformPermissions = {
  deadLettersRead: 'platform.dead-letters.read',
  deadLettersContent: 'platform.dead-letters.content',
  deadLettersReplay: 'platform.dead-letters.replay',
  deadLettersDiscard: 'platform.dead-letters.discard',
} as const;

export const deadLetterKinds = ['Message', 'Job'] as const;
export type DeadLetterKindFilter = (typeof deadLetterKinds)[number];
