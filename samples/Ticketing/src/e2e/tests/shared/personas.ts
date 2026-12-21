/** A persona of personas.json: the fake identity provider signs them in without a password. */
export interface Persona {
  id: string;
}

export type Buyer = Persona;

export const bob: Buyer = { id: 'bob' };
export const carol: Buyer = { id: 'carol' };

/** The back office of acme-events. */
export const alice: Persona = { id: 'alice' };
