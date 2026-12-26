import type { SignInStep } from '../step.js';
import { SetUpTwoFactorStep } from './SetUpTwoFactorStep.js';
import { TwoFactorStep } from './TwoFactorStep.js';

/** The steps of `Moderato.Modules.Identity.TwoFactor`: `startAccount({ steps: twoFactorSteps })`. */
export const twoFactorSteps: Readonly<Record<'two-factor' | 'set-up-two-factor', SignInStep>> = {
  'two-factor': TwoFactorStep,
  'set-up-two-factor': SetUpTwoFactorStep,
};
