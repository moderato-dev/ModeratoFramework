import { expect, it } from 'vitest';
import { languageName } from './languageName.js';

it.each([
  ['en', 'English'],
  ['nl', 'Nederlands'],
  ['fr', 'Français'],
])('names %s as its speakers do', (language, name) => {
  expect(languageName(language)).toBe(name);
});
