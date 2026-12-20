import { Button, Dialog, Menu, Popover, Text } from '@moderato-dev/ui-contracts';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { fn } from 'storybook/test';

const meta = { title: 'Overlays' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

function DialogDemo({
  role,
  isDismissable,
  open = false,
}: {
  role?: 'dialog' | 'alertdialog';
  isDismissable?: boolean;
  open?: boolean;
}) {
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
        {...(role ? { role } : {})}
        {...(isDismissable === undefined ? {} : { isDismissable })}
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
      >
        <Text>The balance must be zero. This cannot be undone.</Text>
      </Dialog>
    </>
  );
}

export const DialogClosed: Story = { render: () => <DialogDemo /> };
export const DialogOpen: Story = { render: () => <DialogDemo open /> };
export const AlertDialog: Story = { render: () => <DialogDemo role="alertdialog" isDismissable={false} open /> };

export const PopoverStory: Story = {
  name: 'Popover',
  render: () => (
    <Popover trigger="What is an IBAN?">
      <Text>The international number of a bank account.</Text>
    </Popover>
  ),
};

export const MenuStory: Story = {
  name: 'Menu',
  render: () => (
    <Menu
      label="Actions"
      onAction={fn()}
      items={[
        { id: 'rename', label: 'Rename' },
        { id: 'export', label: 'Export statements', isDisabled: true },
        { id: 'close', label: 'Close account', tone: 'danger' },
      ]}
    />
  ),
};
