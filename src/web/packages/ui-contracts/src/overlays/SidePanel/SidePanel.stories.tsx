import type { SidePanelProps } from '../../index.js';
import { Button, DescriptionList, SidePanel, Table, Text } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';
import { useState } from 'react';
import { fn } from 'storybook/test';

const meta = { title: 'Overlays/SidePanel' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

const halls = [
  { id: 'main', name: 'Main Hall', seats: 480 },
  { id: 'studio', name: 'Studio', seats: 60 },
];

function HallsDemo({
  open,
  children,
  ...props
}: Partial<Pick<SidePanelProps, 'isModal' | 'actions' | 'children'>> & { open?: string }) {
  const [hallId, setHallId] = useState(open);
  const hall = halls.find(({ id }) => id === hallId);
  return (
    <SidePanel
      isOpen={hall !== undefined}
      onOpenChange={() => {
        setHallId(undefined);
      }}
      title={hall?.name ?? ''}
      main={
        <Table
          caption="Halls"
          columns={[
            { id: 'name', header: 'Name', isRowHeader: true, cell: (row) => row.name },
            { id: 'seats', header: 'Seats', align: 'end', cell: (row) => row.seats },
          ]}
          rows={halls}
          getRowId={(row) => row.id}
          onRowAction={setHallId}
        />
      }
      {...props}
    >
      {children ?? (
        <DescriptionList items={[{ term: 'Seats', description: String(hall?.seats ?? '') }]} />
      )}
    </SidePanel>
  );
}

export const Phone: Story = {
  render: () => (
    <div style={{ width: '20rem' }}>
      <SidePanel
        isOpen
        onOpenChange={fn()}
        title="Setting Tenant/Reservations:Orders:MaxTicketsPerOrder"
        main={<Text>Settings</Text>}
      >
        <DescriptionList items={[{ term: 'New', description: '6' }]} />
      </SidePanel>
    </div>
  ),
};
export const Closed: Story = { render: () => <HallsDemo /> };
export const BesideTheList: Story = { render: () => <HallsDemo open="main" /> };
export const Modal: Story = {
  render: () => <HallsDemo open="main" isModal actions={<Button>Save</Button>} />,
};
export const LongContent: Story = {
  render: () => (
    <HallsDemo open="studio" isModal actions={<Button>Save</Button>}>
      {Array.from({ length: 30 }, (_, row) => (
        <Text key={row}>{`Row ${String(row + 1)}: two seats for wheelchairs, near the exit.`}</Text>
      ))}
    </HallsDemo>
  ),
};
