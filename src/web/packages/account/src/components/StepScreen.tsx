import type { SignInProblem, SignInState } from '../flow.js';
import type { SignInStep } from '../step.js';
import type { SignIn } from '../useSignIn.js';
import { ChangePasswordStep } from './ChangePasswordStep.js';
import { IdentifierStep } from './IdentifierStep.js';
import { LinkLoginStep } from './LinkLoginStep.js';
import { MergeUsersStep } from './MergeUsersStep.js';
import { PasswordStep } from './PasswordStep.js';
import { ProblemAlert } from './ProblemAlert.js';

export interface StepScreenProps extends Pick<SignIn, 'isPending' | 'send'> {
  state: SignInState;
  problem: SignInProblem | undefined;
  steps: Readonly<Record<string, SignInStep>>;
  onLeave: (url: string) => void;
}

const ownSteps: Readonly<Record<string, SignInStep>> = {
  'change-password': ChangePasswordStep,
  'link-login': LinkLoginStep,
  'merge-users': MergeUsersStep,
};

/** The screen of the step; a step whose package is not in this build cannot be shown, so nobody gets past it. */
export function StepScreen({ state, problem, isPending, steps, send, onLeave }: StepScreenProps) {
  if (state.step === 'identifier') {
    return (
      <IdentifierStep
        state={state}
        isPending={isPending}
        onLeave={onLeave}
        onIdentify={(userName) => {
          send((flow) => flow.identify(userName));
        }}
        onPasskey={() => {
          send((flow) => flow.usePasskey());
        }}
      />
    );
  }
  if (state.step === 'password') {
    const { forgotPasswordUrl } = state;
    return (
      <PasswordStep
        userName={state.userName ?? ''}
        isPending={isPending}
        onForgot={
          forgotPasswordUrl === undefined
            ? undefined
            : () => {
                onLeave(forgotPasswordUrl);
              }
        }
        onSubmit={(password) => {
          send((flow) => flow.checkPassword(password));
        }}
      />
    );
  }

  const Step = ownSteps[state.step] ?? steps[state.step];
  return Step ? (
    <Step
      state={state}
      problem={problem}
      isPending={isPending}
      onComplete={(input) => {
        send((flow) => flow.complete(state.step, input));
      }}
      onPasskey={(use) => {
        send((flow) => flow.completeWithPasskey(state.step, use));
      }}
      onLeave={onLeave}
    />
  ) : (
    <ProblemAlert problem={{ code: 'unknown-step' }} />
  );
}
