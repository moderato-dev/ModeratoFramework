import type { ApiProblem } from '@moderato-dev/api';
import type { SessionWatchOptions } from './session.js';
import { signInOpener } from './sign-in-actions.js';

/** What the server asks for on top of the session: a second step, a more recent sign-in or another provider. */
export interface StepUpQuestion {
  /** As the server wrote it; it goes back unchanged in the address of the sign-in. */
  stepUp: string;
  /** The sign-in method that is needed, when it is a certain one. */
  scheme: string | undefined;
  /** Why, translated by the server. */
  reason: string | undefined;
}

/** The extra sign-in step that a role, a permission, a part of the app or an action needs (ADR-0047). */
export interface StepUpWatch {
  question: () => StepUpQuestion | null;
  subscribe: (listener: () => void) => () => void;
  /** The API asked for it; the first question stays until it is answered or put away. */
  ask: (question: StepUpQuestion) => void;
  close: () => void;
  /** As the sign-in of an expired session: a new tab, in an iOS standalone app the same window. */
  signIn: () => void;
}

/** The question in a 401; `null`: the session is gone. */
export function stepUpOf({ parameters, detail }: ApiProblem): StepUpQuestion | null {
  const { stepUp, scheme } = parameters;
  return typeof stepUp === 'string'
    ? { stepUp, scheme: typeof scheme === 'string' ? scheme : undefined, reason: detail }
    : null;
}

export function createStepUpWatch(options: SessionWatchOptions): StepUpWatch {
  const openSignIn = signInOpener(options);
  const listeners = new Set<() => void>();
  let question: StepUpQuestion | null = null;
  const set = (value: StepUpQuestion | null) => {
    question = value;
    for (const listener of listeners) {
      listener();
    }
  };
  return {
    question: () => question,
    subscribe(listener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
    ask(asked) {
      if (options.auth && !question) {
        set(asked);
      }
    },
    close() {
      if (question) {
        set(null);
      }
    },
    signIn() {
      if (question) {
        openSignIn(`step-up=${encodeURIComponent(question.stepUp)}`, question.scheme);
      }
    },
  };
}
