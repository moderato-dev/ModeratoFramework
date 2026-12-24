import type { FileFieldItem, FileFieldProps } from './FileField.contract.js';
import { FileField, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Fields/FileField' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

// A drawing instead of a photo: the story needs no server.
const picture = `data:image/svg+xml,${encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40"><rect width="40" height="40" fill="#2a6f97"/><circle cx="20" cy="20" r="10" fill="#f4d35e"/></svg>',
)}`;

const megabyte = 1024 * 1024;

const files: FileFieldItem[] = [
  { id: '1', name: 'floorplan.pdf', size: 2.3 * megabyte, state: 'uploading', progress: 40 },
  { id: '2', name: 'exits.pdf', size: 1.1 * megabyte, state: 'checking' },
  { id: '3', name: 'entrance.png', size: 348_160, state: 'ready', previewUrl: picture },
  {
    id: '4',
    name: 'recording-of-the-rehearsal-of-saturday-evening-in-the-large-hall.mp4',
    size: 90 * megabyte,
    state: 'failed',
    error: 'This file is too large.',
  },
  {
    id: '5',
    name: 'hall.png',
    size: 512_000,
    state: 'failed',
    error: 'The server cannot be reached. Check your connection.',
    canRetry: true,
  },
];

export const FileFieldStates: Story = {
  render: () => (
    <Stack gap="lg">
      <FileField
        name="floorplan"
        label="Floor plan"
        description="Visitors see it on the event page."
        files={[]}
        onSelect={() => undefined}
        onRemove={() => undefined}
        types={['pdf', 'png']}
        maxSize={10 * megabyte}
      />
      <FileField
        name="attachments"
        label="Attachments"
        files={files}
        onSelect={() => undefined}
        onRemove={() => undefined}
        onRetry={() => undefined}
        types={['pdf', 'png']}
        maxSize={10 * megabyte}
        allowsMultiple
      />
    </Stack>
  ),
};

const Example = (props: Partial<FileFieldProps>) => (
  <FileField
    name="floorplan"
    label="Floor plan"
    files={[]}
    onSelect={() => undefined}
    onRemove={() => undefined}
    onRetry={() => undefined}
    types={['pdf', 'png']}
    maxSize={10 * megabyte}
    {...props}
  />
);

export const FileFieldErrorAndDisabled: Story = {
  render: () => (
    <Stack gap="lg">
      <Example isRequired error="Add a floor plan." />
      <Example name="disabled" label="Disabled" files={files.slice(2, 3)} isDisabled />
      <Example name="read-only" label="Read only" files={files.slice(2, 3)} isReadOnly />
    </Stack>
  ),
};
