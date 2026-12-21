import { readFileSync } from 'node:fs';

/** A persona of personas.json: the fake identity provider signs them in without a password. */
export interface Persona {
  id: string;
}

/** The first persona of personas.json: never a name in a test, the `tenants` template parameter decides it. */
export const firstPersona: Persona = (
  JSON.parse(readFileSync(new URL('../../../../personas.json', import.meta.url), 'utf8')) as Persona[]
)[0]!;
