import { useCallback, useEffect, useState } from 'react';
import type { SignInAnswer, SignInFlow, SignInProblem, SignInState } from './flow.js';

export interface SignIn {
  /** Undefined until the server answered for the first time. */
  state: SignInState | undefined;
  problem: SignInProblem | undefined;
  isPending: boolean;
  send: (request: (flow: SignInFlow) => Promise<SignInAnswer>) => void;
}

const otherStep = 'bff.sign-in-step-mismatch';

async function answerOf(flow: SignInFlow, request: Promise<SignInAnswer>) {
  const answer = await request;
  if ('state' in answer || answer.problem.code !== otherStep) {
    return answer;
  }
  // Over time, or another tab went on: show where the server is.
  const shown = await flow.show();
  return 'state' in shown ? { ...shown, problem: answer.problem } : shown;
}

/** The sign-in as the server sees it; `goTo` leaves the page when it is done. */
export function useSignIn(flow: SignInFlow, goTo: (url: string) => void): SignIn {
  const [state, setState] = useState<SignInState>();
  const [problem, setProblem] = useState<SignInProblem>();
  const [isPending, setIsPending] = useState(true);

  const handle = useCallback(
    async (request: Promise<SignInAnswer>) => {
      const answer = await answerOf(flow, request);
      if ('state' in answer && answer.state.step === 'done') {
        goTo(answer.state.url ?? '/'); // stays pending: the page is leaving
        return;
      }
      setProblem('problem' in answer ? answer.problem : undefined);
      setState((current) => ('state' in answer ? answer.state : current));
      setIsPending(false);
    },
    [flow, goTo],
  );

  useEffect(() => {
    void handle(flow.show());
  }, [flow, handle]);

  return {
    state,
    problem,
    isPending,
    send: (request) => {
      if (isPending) {
        return;
      }
      setProblem(undefined); // the same refusal again is a new alert for a screen reader
      setIsPending(true);
      void handle(request(flow));
    },
  };
}
