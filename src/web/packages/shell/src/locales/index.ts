import { en } from './en.js';
import { nl } from './nl.js';

export type { ShellKey } from './en.js';

/** Language → the shell's texts. A new language: one file + one line here. */
export const shellLocales = { en, nl } as const;
