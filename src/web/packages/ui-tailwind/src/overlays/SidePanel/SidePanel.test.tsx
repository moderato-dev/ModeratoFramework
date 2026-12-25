import type { SidePanelProps } from '@moderato-dev/ui-contracts';
import { Dialog, SidePanel, Tree } from '@moderato-dev/ui-contracts/components';
import { fireEvent, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

function PanelHarness({
  initial,
  onOpenChange,
  children,
  ...props
}: Partial<SidePanelProps> & { initial?: string }) {
  const [hall, setHall] = useState(initial);
  return (
    <SidePanel
      isOpen={hall !== undefined}
      onOpenChange={(isOpen) => {
        onOpenChange?.(isOpen);
        setHall(undefined);
      }}
      title={hall ?? ''}
      testId="panel"
      main={['Main Hall', 'Studio'].map((name) => (
        <button
          key={name}
          type="button"
          data-testid={name}
          onClick={() => {
            setHall(name);
          }}
        />
      ))}
      {...props}
    >
      {children ?? <input data-testid="field" />}
    </SidePanel>
  );
}

const halls = ['Main Hall', 'Studio'].map((name) => ({ id: name, label: name }));

function TreePanelHarness({ isModal }: { isModal: boolean }) {
  const [hall, setHall] = useState<string>();
  return (
    <SidePanel
      isModal={isModal}
      isOpen={hall !== undefined}
      onOpenChange={() => {
        setHall(undefined);
      }}
      title={hall ?? ''}
      testId="panel"
      main={
        <Tree
          aria-label="Halls"
          nodes={halls}
          selectionMode="single"
          selectedIds={new Set(hall ? [hall] : [])}
          onSelectionChange={(ids) => {
            setHall([...ids][0]);
          }}
          testId="halls"
        />
      }
    >
      <input data-testid="field" />
    </SidePanel>
  );
}

const panel = () => screen.queryByTestId('panel');

describe('SidePanel', () => {
  describe.each([
    ['not modal', false],
    ['modal', true],
  ])('%s', (_, isModal) => {
    it('gets the focus when opened, and gives it back to the opener on Escape', async () => {
      renderUi(<PanelHarness isModal={isModal} />);
      expect(panel()).not.toBeInTheDocument();
      await userEvent.click(screen.getByTestId('Studio'));
      expect(panel()).toHaveAccessibleName('Studio');
      expect(panel()).toHaveFocus();
      await userEvent.keyboard('{Escape}');
      expect(panel()).not.toBeInTheDocument();
      await waitFor(() => {
        expect(screen.getByTestId('Studio')).toHaveFocus();
      });
    });

    it('gets the focus from a tree item clicked with the mouse, and gives it back', async () => {
      renderUi(<TreePanelHarness isModal={isModal} />);
      await userEvent.click(screen.getByTestId('halls-Studio'));
      expect(panel()).toHaveFocus();
      await userEvent.click(screen.getByTestId('panel-close'));
      await waitFor(() => {
        expect(screen.getByTestId('halls-Studio')).toHaveFocus();
      });
    });

    it('closes with its close button', async () => {
      const onOpenChange = vi.fn();
      renderUi(<PanelHarness isModal={isModal} initial="Studio" onOpenChange={onOpenChange} />);
      await userEvent.click(screen.getByTestId('panel-close'));
      expect(onOpenChange).toHaveBeenCalledExactlyOnceWith(false);
      expect(panel()).not.toBeInTheDocument();
    });

    it('stays open on Escape in a dialog inside it', () => {
      const onDialogChange = vi.fn();
      renderUi(
        <PanelHarness isModal={isModal} initial="Studio">
          <Dialog isOpen onOpenChange={onDialogChange} title="Sure?" testId="dialog">
            <input data-testid="dialog-field" />
          </Dialog>
        </PanelHarness>,
      );
      fireEvent.keyDown(screen.getByTestId('dialog-field'), { key: 'Escape' });
      expect(panel()).toBeInTheDocument();
    });
  });

  describe('not modal', () => {
    it('is a region; the list stays usable and shows another record in the open panel', async () => {
      renderUi(<PanelHarness initial="Main Hall" />);
      expect(screen.getByRole('region', { name: 'Main Hall' })).toBe(panel());
      await userEvent.click(screen.getByTestId('Studio'));
      expect(panel()).toHaveAccessibleName('Studio');
      expect(screen.getByTestId('Studio')).toHaveFocus();
    });

    it('gives the focus back to the record chosen last', async () => {
      renderUi(<PanelHarness />);
      await userEvent.click(screen.getByTestId('Main Hall'));
      await userEvent.click(screen.getByTestId('Studio'));
      await userEvent.click(screen.getByTestId('panel-close'));
      expect(screen.getByTestId('Studio')).toHaveFocus();
    });

    it('does not trap the focus', async () => {
      renderUi(<PanelHarness initial="Studio" />);
      screen.getByTestId('field').focus();
      await userEvent.tab({ shift: true });
      await userEvent.tab({ shift: true });
      expect(screen.getByTestId('Studio')).toHaveFocus();
    });

    it('leaves the focus alone when it is open from the start', () => {
      renderUi(<PanelHarness initial="Studio" />);
      expect(document.body).toHaveFocus();
    });
  });

  describe('modal', () => {
    it('is a dialog that hides the page behind it and keeps the focus inside', async () => {
      renderUi(<PanelHarness isModal initial="Studio" />);
      expect(screen.getByRole('dialog', { name: 'Studio' })).toBe(panel());
      expect(screen.getAllByRole('button')).not.toContain(screen.getByTestId('Studio'));
      screen.getByTestId('field').focus();
      await userEvent.tab();
      expect(panel()).toContainElement(document.activeElement as HTMLElement);
    });

    it('closes on a click outside, not on a click inside', async () => {
      renderUi(<PanelHarness isModal initial="Studio" />);
      await userEvent.click(screen.getByTestId('field'));
      expect(panel()).toBeInTheDocument();
      await userEvent.click(document.body);
      expect(panel()).not.toBeInTheDocument();
    });
  });
});
