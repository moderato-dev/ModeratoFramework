import { useTranslation } from '@moderato-dev/i18n';
import { Dialog } from '@moderato-dev/ui-contracts/components';
import { useQuery } from '@tanstack/react-query';
import { getInvitationChoices } from '../../queries.js';
import { InviteForm } from './InviteForm.js';

interface InviteDialogProps {
  onClose: () => void;
}

export function InviteDialog({ onClose }: InviteDialogProps) {
  const { t } = useTranslation('identity');
  const { data: choices } = useQuery(getInvitationChoices());
  if (!choices) {
    return null;
  }
  return (
    <Dialog
      isOpen
      testId="invite-dialog"
      title={t('invite.title')}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
    >
      <InviteForm choices={choices} onDone={onClose} />
    </Dialog>
  );
}
