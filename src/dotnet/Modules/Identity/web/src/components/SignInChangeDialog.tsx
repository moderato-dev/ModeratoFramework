import { Dialog } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';

interface SignInChangeDialogProps {
  title: string;
  /** False while it shows something that nobody can read again. */
  isDismissable?: boolean;
  onClose: () => void;
  children: ReactNode;
}

/** One change of how the user signs in, in one or more steps. */
export function SignInChangeDialog({
  title,
  isDismissable = true,
  onClose,
  children,
}: SignInChangeDialogProps) {
  return (
    <Dialog
      isOpen
      testId="sign-in-change-dialog"
      title={title}
      isDismissable={isDismissable}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
    >
      {children}
    </Dialog>
  );
}
