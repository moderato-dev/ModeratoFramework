export interface Persona {
  id: string;
}

export type Buyer = Persona;

export const bob: Buyer = { id: 'bob' };
export const carol: Buyer = { id: 'carol' };

export const alice: Persona = { id: 'alice' };
