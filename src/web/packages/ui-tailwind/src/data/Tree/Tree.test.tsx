import type { TreeNode, TreeProps } from '@moderato-dev/ui-contracts';
import { Tree } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

const nodes: TreeNode[] = [
  {
    id: 'catalog',
    label: 'Catalog',
    children: [
      {
        id: 'halls',
        label: 'Halls',
        children: [
          { id: 'halls.read', label: 'See halls' },
          { id: 'halls.manage', label: 'Change halls' },
        ],
      },
      { id: 'performances', label: 'Performances' },
    ],
  },
  {
    id: 'payments',
    label: 'Payments',
    children: [
      { id: 'payments.read', label: 'See payments' },
      { id: 'payments.refund', label: 'Refund', isDisabled: true },
    ],
  },
];
const allOpen = new Set(['catalog', 'halls', 'payments']);

function TreeHarness({
  initial = [],
  onSelectionChange,
  ...props
}: Partial<TreeProps> & { initial?: string[] }) {
  const [selectedIds, setSelectedIds] = useState<ReadonlySet<string>>(new Set(initial));
  return (
    <Tree
      aria-label="Permissions"
      nodes={nodes}
      testId="tree"
      {...props}
      selectedIds={selectedIds}
      onSelectionChange={(ids) => {
        onSelectionChange?.(ids);
        setSelectedIds(ids);
      }}
    />
  );
}

const row = (id: string) => screen.getByTestId(`tree-${id}`);
const checkbox = (id: string) => within(row(id)).getByRole<HTMLInputElement>('checkbox');

describe('Tree', () => {
  it('is a named treegrid of which each row tells its level and position', () => {
    renderUi(<TreeHarness defaultExpandedIds={allOpen} />);
    expect(screen.getByRole('treegrid', { name: 'Permissions' })).toBe(screen.getByTestId('tree'));
    expect(row('halls.manage')).toHaveAttribute('aria-level', '3');
    expect(row('halls.manage')).toHaveAttribute('aria-posinset', '2');
    expect(row('halls.manage')).toHaveAttribute('aria-setsize', '2');
  });

  describe('opening and closing', () => {
    it('opens with Right and closes with Left; Left on an item goes to its group', async () => {
      const onExpandedChange = vi.fn();
      renderUi(<TreeHarness onExpandedChange={onExpandedChange} />);
      await userEvent.tab();
      expect(row('catalog')).toHaveFocus();
      expect(row('catalog')).toHaveAttribute('aria-expanded', 'false');
      await userEvent.keyboard('{ArrowRight}');
      expect(onExpandedChange).toHaveBeenLastCalledWith(new Set(['catalog']));
      await userEvent.keyboard('{ArrowDown}');
      expect(row('halls')).toHaveFocus();
      await userEvent.keyboard('{ArrowLeft}');
      expect(row('catalog')).toHaveFocus();
      await userEvent.keyboard('{ArrowLeft}');
      expect(screen.queryByTestId('tree-halls')).not.toBeInTheDocument();
    });

    it('opens a group with its toggle without choosing it', async () => {
      const onSelectionChange = vi.fn();
      renderUi(<TreeHarness selectionMode="single" onSelectionChange={onSelectionChange} />);
      await userEvent.click(screen.getByTestId('tree-catalog-toggle'));
      expect(row('halls')).toBeInTheDocument();
      expect(onSelectionChange).not.toHaveBeenCalled();
    });

    it('opens a group with a click on its row when nothing can be chosen', async () => {
      renderUi(<TreeHarness />);
      await userEvent.click(row('catalog'));
      expect(row('halls')).toBeInTheDocument();
    });

    it('shows the groups of expandedIds only, when it is given', async () => {
      const onExpandedChange = vi.fn();
      renderUi(
        <TreeHarness expandedIds={new Set(['payments'])} onExpandedChange={onExpandedChange} />,
      );
      expect(row('payments.read')).toBeInTheDocument();
      await userEvent.click(row('catalog'));
      expect(onExpandedChange).toHaveBeenCalledWith(new Set(['payments', 'catalog']));
      expect(screen.queryByTestId('tree-halls')).not.toBeInTheDocument();
    });
  });

  it('jumps to a label while typing', async () => {
    renderUi(<TreeHarness defaultExpandedIds={allOpen} />);
    await userEvent.tab();
    await userEvent.keyboard('perf');
    expect(row('performances')).toHaveFocus();
  });

  it('chooses one item or group with single selection, and keeps it on a second click', async () => {
    const onSelectionChange = vi.fn();
    renderUi(<TreeHarness selectionMode="single" onSelectionChange={onSelectionChange} />);
    await userEvent.click(row('catalog'));
    await userEvent.click(row('payments'));
    expect(onSelectionChange).toHaveBeenLastCalledWith(new Set(['payments']));
    await userEvent.click(row('payments'));
    expect(row('payments')).toHaveAttribute('aria-selected', 'true');
    expect(row('catalog')).toHaveAttribute('aria-selected', 'false');
  });

  describe('with multiple selection', () => {
    const renderMultiple = (initial: string[] = []) => {
      const onSelectionChange = vi.fn();
      renderUi(
        <TreeHarness
          selectionMode="multiple"
          defaultExpandedIds={allOpen}
          initial={initial}
          onSelectionChange={onSelectionChange}
        />,
      );
      return onSelectionChange;
    };

    it('chooses every item under a group, and reports the items only', async () => {
      const onSelectionChange = renderMultiple();
      await userEvent.click(checkbox('catalog'));
      expect(onSelectionChange).toHaveBeenLastCalledWith(
        new Set(['halls.read', 'halls.manage', 'performances']),
      );
      expect(checkbox('halls')).toBeChecked();
      await userEvent.click(checkbox('catalog'));
      expect(onSelectionChange).toHaveBeenLastCalledWith(new Set());
    });

    it('shows a dash on the groups above when only a part is chosen, and Space completes them', async () => {
      const onSelectionChange = renderMultiple(['halls.read', 'halls.manage']);
      expect(checkbox('halls')).toBeChecked();
      expect(checkbox('catalog')).toBePartiallyChecked();
      await userEvent.click(checkbox('halls.read'));
      expect(checkbox('halls')).toBePartiallyChecked();
      await userEvent.tab({ shift: true });
      await userEvent.tab();
      await userEvent.keyboard('{Home} ');
      expect(onSelectionChange).toHaveBeenLastCalledWith(
        new Set(['halls.read', 'halls.manage', 'performances']),
      );
    });

    it('leaves a disabled item as it is, and lets the group be cleared again', async () => {
      const onSelectionChange = renderMultiple();
      await userEvent.click(checkbox('payments'));
      expect(onSelectionChange).toHaveBeenLastCalledWith(new Set(['payments.read']));
      expect(checkbox('payments')).toBePartiallyChecked();
      await userEvent.click(checkbox('payments'));
      expect(onSelectionChange).toHaveBeenLastCalledWith(new Set());
      expect(checkbox('payments.refund')).toBeDisabled();
    });

    it('keeps the selection on Escape and chooses all with Ctrl+A', async () => {
      const onSelectionChange = renderMultiple(['performances']);
      await userEvent.tab();
      await userEvent.keyboard('{Escape}');
      expect(onSelectionChange).not.toHaveBeenCalled();
      await userEvent.keyboard('{Control>}a{/Control}');
      expect(onSelectionChange).toHaveBeenLastCalledWith(
        new Set(['performances', 'halls.read', 'halls.manage', 'payments.read']),
      );
    });
  });

  it('shows the empty state without nodes', () => {
    renderUi(<Tree aria-label="Files" nodes={[]} emptyState="No files yet" />);
    expect(screen.getByRole('treegrid')).toHaveTextContent('No files yet');
  });

  it('behaves the same virtualized', async () => {
    const onSelectionChange = vi.fn();
    renderUi(
      <TreeHarness
        selectionMode="multiple"
        isVirtualized
        defaultExpandedIds={allOpen}
        onSelectionChange={onSelectionChange}
      />,
    );
    await userEvent.tab();
    await userEvent.keyboard('{End}{ArrowUp}{ArrowLeft}{ArrowLeft}');
    expect(row('payments')).toHaveAttribute('aria-expanded', 'false');
    await userEvent.keyboard(' ');
    expect(onSelectionChange).toHaveBeenLastCalledWith(new Set(['payments.read']));
  });
});
