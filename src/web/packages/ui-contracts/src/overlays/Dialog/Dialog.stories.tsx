import type { DialogProps } from '../../index.js';
import { Button, Dialog, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';

const meta = { title: 'Overlays/Dialog' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

function DialogDemo({
  open = false,
  ...props
}: Pick<DialogProps, 'role' | 'isDismissable'> & { open?: boolean }) {
  const [isOpen, setOpen] = useState(open);
  return (
    <>
      <Button
        onPress={() => {
          setOpen(true);
        }}
      >
        Close account…
      </Button>
      <Dialog
        isOpen={isOpen}
        onOpenChange={setOpen}
        title="Close this account?"
        actions={
          <>
            <Button
              onPress={() => {
                setOpen(false);
              }}
            >
              Cancel
            </Button>
            <Button
              variant="danger"
              onPress={() => {
                setOpen(false);
              }}
            >
              Close account
            </Button>
          </>
        }
        {...props}
      >
        <Text>The balance must be zero. This cannot be undone.</Text>
      </Dialog>
    </>
  );
}

export const DialogClosed: Story = { render: () => <DialogDemo /> };
export const DialogOpen: Story = { render: () => <DialogDemo open /> };
export const AlertDialog: Story = {
  render: () => <DialogDemo role="alertdialog" isDismissable={false} open />,
};
