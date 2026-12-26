/** How adding a login ended: `/bff/login/add` comes back with `?login=`. */
export const loginResults = ['added', 'merged', 'own', 'in-use', 'refused', 'stopped'] as const;

export type LoginResult = (typeof loginResults)[number];

const tones = {
  added: 'success',
  merged: 'success',
  own: 'info',
  stopped: 'info',
  'in-use': 'danger',
  refused: 'danger',
} as const;

export const toneOf = (result: LoginResult) => tones[result];
