import { useState } from 'react';
import type { Answer, SignInProblem } from './request.js';

export interface Send {
  isDone: boolean;
  isPending: boolean;
  problem: SignInProblem | undefined;
  send: (request: Promise<Answer<void>>) => void;
}

/** One request of a page: not sent yet, under way, refused or done. */
export function useSend(): Send {
  const [answer, setAnswer] = useState<Answer<void>>();
  const [isPending, setIsPending] = useState(false);
  return {
    isDone: answer !== undefined && 'value' in answer,
    isPending,
    problem: answer && 'problem' in answer ? answer.problem : undefined,
    send: (request) => {
      setAnswer(undefined); // the same refusal again is a new alert for a screen reader
      setIsPending(true);
      void request.then((received) => {
        setAnswer(received);
        setIsPending(false);
      });
    },
  };
}
