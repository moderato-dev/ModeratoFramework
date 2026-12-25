import type { SignInStep } from '../step.js';
import { ChooseTenantStep } from './ChooseTenantStep.js';
import { ConsentStep } from './ConsentStep.js';

/** The steps of `Moderato.Modules.AuthorizationServer`: `startAccount({ steps: connectSteps })`. */
export const connectSteps: Readonly<Record<'choose-tenant' | 'consent', SignInStep>> = {
  'choose-tenant': ChooseTenantStep,
  consent: ConsentStep,
};
