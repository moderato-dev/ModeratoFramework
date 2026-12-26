import { expect, it } from 'vitest';
import { userLabel } from './userLabel.js';

it.each([
  [{ displayName: 'Ada King', email: 'ada@x.io', userName: 'ada' }, 'Ada King'],
  [{ displayName: '', email: 'ada@x.io', userName: 'ada' }, 'ada@x.io'],
  [{ displayName: ' ', email: null, userName: 'ada' }, 'ada'],
  [{ displayName: '' }, ''],
])('shows %j as "%s"', (user, label) => {
  expect(userLabel(user)).toBe(label);
});
