import { AppFrame, Breadcrumb, Button, Link, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { userEvent } from 'storybook/test';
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

export const ThreeLevels: Story = {
  render: () => <BreadcrumbDemo />,
  // The buttons load later than the text: without them the image misses their arrows.
  play: async ({ canvas }) => {
    await canvas.findByRole('button', { name: /Studio/ });
  },
};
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
const header = () => (
  <AppFrame
    navigationLabel="Main"
    navigation={
      <>
        <Link to="/desks" variant="standalone">
          Desks
        </Link>
        <BreadcrumbDemo />
      </>
    }
    actions={<Button size="sm">Sign out</Button>}
  >
    <Text>Reserve a desk in this branch.</Text>
  </AppFrame>
);
// The frame brings its own `<main>`: the preview adds none.
export const Header: Story = { parameters: { layout: 'fullscreen' }, render: header };
export const PhoneHeader: Story = {
  parameters: { layout: 'fullscreen' },
  render: () => <div style={{ width: '21rem' }}>{header()}</div>,
};
export const LongNames: Story = {
  render: () => (
    <div style={{ width: '40rem' }}>
      <BreadcrumbDemo
        levels={levels.map((level) => ({
          ...level,
          label: `${level.label} for the whole of the northern region and its islands`,
        }))}
      />
    </div>
  ),
};

// Opens the list of the project.
const open: Story['play'] = async ({ canvas }) => {
  await userEvent.click(canvas.getByTestId('units-project'));
};

export const ListOpen: Story = { render: () => <BreadcrumbDemo />, play: open };
export const ListLoading: Story = {
  render: () => <BreadcrumbDemo options={[]} isLoading />,
  play: open,
};
export const ListNothingFound: Story = {
  render: () => <BreadcrumbDemo options={[]} />,
  play: open,
};
export const ListMoreThanShown: Story = { render: () => <BreadcrumbDemo hasMore />, play: open };
export const ListFailed: Story = {
  render: () => <BreadcrumbDemo options={[]} error="The server cannot be reached." />,
  play: open,
};
export const PhoneHiddenLevels: Story = {
  ...Phone,
  play: async ({ canvas }) => {
    await userEvent.click(canvas.getByTestId('units-more'));
  },
};
