import { useTranslation } from '@moderato-dev/i18n';
import { TextField } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { invalidInvitation, type InvitationLink, type OpenedInvitation } from '../invitation.js';
import type { SignInProblem } from '../request.js';
import { AccountField } from './AccountField.js';
import { NewPasswordForm } from './NewPasswordForm.js';
import { ProblemAlert } from './ProblemAlert.js';

export interface InvitationAccountFormProps {
  opened: OpenedInvitation;
  invitation: InvitationLink;
  goTo: (url: string) => void;
  /** Somebody used the link meanwhile, or it expired. */
  onInvalid: () => void;
}

/** The new account of an invited person: a name and a password. */
export function InvitationAccountForm(props: InvitationAccountFormProps) {
  const { opened, invitation, goTo, onInvalid } = props;
  const { t } = useTranslation('account');
  const [name, setName] = useState('');
  const [isNameMissing, setIsNameMissing] = useState(false);
  const [isPending, setIsPending] = useState(false);
  const [problem, setProblem] = useState<SignInProblem>();

  const accept = async (displayName: string, password: string) => {
    setProblem(undefined);
    setIsPending(true);
    const answer = await invitation.accept(opened.email, displayName, password);
    if ('value' in answer) {
      goTo(answer.value);
      return;
    }
    setIsPending(false);
    if (answer.problem.code === invalidInvitation) {
      onInvalid();
      return;
    }
    setProblem(answer.problem);
  };

  const refusal = problem?.reasons ? problem : undefined;
  return (
    <>
      {!refusal && <ProblemAlert problem={problem} otherText={t('problem.other')} />}
      <NewPasswordForm
        title={t('invitation.title')}
        submitText={t('invitation.accept')}
        rules={opened.passwordRules ?? undefined}
        refusal={refusal}
        isPending={isPending}
        onSubmit={(password) => {
          setIsNameMissing(name.trim() === '');
          if (name.trim() !== '') {
            void accept(name.trim(), password);
          }
        }}
      >
        <AccountField userName={opened.email} />
        <TextField
          name="name"
          testId="name"
          label={t('invitation.name')}
          autoComplete="name"
          isRequired
          value={name}
          onChange={setName}
          error={isNameMissing ? t('invitation.nameRequired') : undefined}
        />
      </NewPasswordForm>
    </>
  );
}
