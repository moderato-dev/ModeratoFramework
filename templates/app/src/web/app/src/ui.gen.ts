// Written by moderatoUi() of vite.config.ts: the type check of the component binding. Do not edit.
import type * as Contracts1 from '@moderato-dev/ui-contracts/components';
import type * as Set1 from '@moderato-dev/ui-tailwind';

type Fits<Contracts, Bound extends Contracts> = Bound;
type Needed = Omit<typeof Contracts1, never>;
type Combined = Omit<typeof Set1, never>;
type Replaced = {
};
export type Binding = Fits<Needed, Combined & Replaced>;
