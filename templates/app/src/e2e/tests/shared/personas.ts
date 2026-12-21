import { readFileSync } from 'node:fs';

export interface Persona {
  id: string;
}

// Never a persona name in a test: the `tenants` template parameter decides it.
export const firstPersona: Persona = (
  JSON.parse(
    readFileSync(new URL('../../../../personas.json', import.meta.url), 'utf8'),
  ) as Persona[]
)[0]!;
