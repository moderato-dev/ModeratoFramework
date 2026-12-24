import { Breadcrumb } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import type { BreadcrumbLevel, BreadcrumbProps } from './Breadcrumb.contract.js';

const meta = { title: 'Navigation/Breadcrumb' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const levels: readonly BreadcrumbLevel[] = [
  { id: 'tenant', kind: 'Organisation', label: 'Acme', href: '/t/acme/' },
  { id: 'workspace', kind: 'Workspace', label: 'Core' },
  { id: 'project', kind: 'Project', label: 'Studio' },
];

const units: Record<string, readonly string[]> = {
  workspace: ['Core', 'Labs'],
  project: ['Billing', 'Studio', 'Website'],
};

function BreadcrumbDemo(props: Partial<BreadcrumbProps>) {
  const [open, setOpen] = useState({ level: 'project', search: '' });
  const options = (units[open.level] ?? [])
    .filter((name) => name.toLowerCase().includes(open.search.toLowerCase()))
    .map((name) => ({ id: name, label: name }));
  return (
    <Breadcrumb
      testId="units"
      levels={levels}
      options={options}
      selectedId={levels.find((level) => level.id === open.level)?.label ?? ''}
      onSearch={(level, search) => {
        setOpen({ level, search });
      }}
      {...props}
    />
  );
}

export const ThreeLevels: Story = { render: () => <BreadcrumbDemo /> };
export const OnlyTheOrganisation: Story = {
  render: () => <BreadcrumbDemo levels={levels.slice(0, 1)} />,
};
export const ArchivedUnit: Story = {
  render: () => (
    <BreadcrumbDemo
      levels={levels.map((level) =>
        level.id === 'project' ? { ...level, status: 'Archived' } : level,
      )}
    />
  ),
};
export const Phone: Story = {
  render: () => (
    <div style={{ width: '20rem' }}>
      <BreadcrumbDemo />
    </div>
  ),
};
export const LongNames: Story = {
  render: () => (
    <BreadcrumbDemo
      levels={levels.map((level) => ({
        ...level,
        label: `${level.label} for the whole of the northern region and its islands`,
      }))}
    />
  ),
};
export const LoadingTheList: Story = {
  render: () => <BreadcrumbDemo options={[]} isLoading />,
};
export const NothingFound: Story = { render: () => <BreadcrumbDemo options={[]} /> };
export const MoreThanShown: Story = { render: () => <BreadcrumbDemo hasMore /> };
export const ListThatFailed: Story = {
  render: () => <BreadcrumbDemo options={[]} error="The server cannot be reached." />,
};
