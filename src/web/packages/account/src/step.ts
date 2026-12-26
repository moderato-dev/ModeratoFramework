import type { ComponentType } from 'react';
import type { SignInProblem, SignInState } from './flow.js';
import type { PasskeyUse } from './passkeys.js';

export interface SignInStepProps {
  state: SignInState;
  /** Why the server refused the last answer. */
  problem: SignInProblem | undefined;
  isPending: boolean;
  /** Sends the answer to the step; the server decides what comes next. */
  onComplete: (input: object) => void;
  /** Lets the browser use a passkey of the user, or make one, and sends it to the step. */
  onPasskey: (use: PasskeyUse) => void;
  /** Goes to another page, such as the identity provider. */
  onLeave: (url: string) => void;
}

/** The screen of a step that a Moderato package adds; its name is the name of the step on the server. */
export type SignInStep = ComponentType<SignInStepProps>;
