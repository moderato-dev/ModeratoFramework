import type { TreeNode } from '../../index.js';
import { EmptyState, StatusBadge, Tree } from '../../components.js';
import { Controlled } from '../../story-helpers.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Data/Tree' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const folders: TreeNode[] = [
  {
    id: 'contracts',
    label: 'Contracts',
    children: [
      { id: 'contracts-2026', label: '2026', children: [{ id: 'lease', label: 'Lease.pdf' }] },
      { id: 'template', label: 'Template.docx' },
    ],
  },
  { id: 'invoices', label: 'Invoices', children: [{ id: 'january', label: 'January.pdf' }] },
  { id: 'readme', label: 'Read me first.txt' },
];
const open = new Set(['contracts', 'contracts-2026']);

export const Basic: Story = {
  render: () => <Tree aria-label="Files" nodes={folders} defaultExpandedIds={open} />,
};

export const Collapsed: Story = {
  render: () => <Tree aria-label="Files" nodes={folders} />,
};

export const ChooseOne: Story = {
  render: () => (
    <Controlled<ReadonlySet<string>> initial={new Set(['template'])}>
      {(selected, setSelected) => (
        <Tree
          aria-label="Files"
          nodes={folders}
          defaultExpandedIds={open}
          selectionMode="single"
          selectedIds={selected}
          onSelectionChange={setSelected}
        />
      )}
    </Controlled>
  ),
};

const permissions: TreeNode[] = [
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
      { id: 'performances.manage', label: 'Change performances' },
    ],
  },
  {
    id: 'payments',
    label: 'Payments',
    children: [
      { id: 'payments.read', label: 'See payments' },
      { id: 'payments.refund', label: 'Refund payments', isDisabled: true },
    ],
  },
];

export const Permissions: Story = {
  render: () => (
    <Controlled<ReadonlySet<string>> initial={new Set(['halls.read', 'payments.read'])}>
      {(selected, setSelected) => (
        <Tree
          aria-label="Permissions of this role"
          nodes={permissions}
          defaultExpandedIds={new Set(['catalog', 'halls', 'payments'])}
          selectionMode="multiple"
          selectedIds={selected}
          onSelectionChange={setSelected}
        />
      )}
    </Controlled>
  ),
};

export const WithDetailAndLongText: Story = {
  render: () => (
    <Tree
      aria-label="Knowledge base"
      defaultExpandedIds={new Set(['guide'])}
      nodes={[
        {
          id: 'guide',
          label: 'Guide',
          detail: '2',
          children: [
            {
              id: 'start',
              label: 'Getting started',
              detail: <StatusBadge kind="draft">Draft</StatusBadge>,
            },
            {
              id: 'long',
              label:
                'What to do when a customer asks for a refund after the performance was moved to another hall, another day or another city, and the tickets were a gift that somebody else paid for with a voucher of last year',
            },
          ],
        },
      ]}
    />
  ),
};

export const Empty: Story = {
  render: () => (
    <Tree aria-label="Files" nodes={[]} emptyState={<EmptyState title="No files yet" />} />
  ),
};

const manyNodes: TreeNode[] = Array.from({ length: 100 }, (_, group) => ({
  id: `g${String(group)}`,
  label: `Folder ${String(group + 1)}`,
  children: Array.from({ length: 50 }, (_, file) => ({
    id: `g${String(group)}-${String(file)}`,
    label: `File ${String(group + 1)}.${String(file + 1)}`,
  })),
}));

export const Virtualized: Story = {
  render: () => (
    <Tree
      aria-label="Archive"
      nodes={manyNodes}
      defaultExpandedIds={new Set(manyNodes.map((node) => node.id))}
      isVirtualized
    />
  ),
};
