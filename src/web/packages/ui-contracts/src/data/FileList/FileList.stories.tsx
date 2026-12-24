import { FileList, Stack } from '../../components.js';
import type { Meta, StoryObj } from '@storybook/react-vite';

const meta = { title: 'Data/FileList' } satisfies Meta;
export default meta;
type Story = StoryObj<typeof meta>;

// A drawing instead of a photo: the story needs no server.
const picture = `data:image/svg+xml,${encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 40 40"><rect width="40" height="40" fill="#2a6f97"/><circle cx="20" cy="20" r="10" fill="#f4d35e"/></svg>',
)}`;

const files = [
  { id: '1', name: 'floorplan.pdf', size: 2_411_724, downloadUrl: '#floorplan' },
  { id: '2', name: 'entrance.png', size: 348_160, downloadUrl: '#entrance', previewUrl: picture },
  {
    id: '3',
    name: 'minutes-of-the-meeting-with-the-fire-department-about-the-emergency-exits-of-hall-b.docx',
    size: 18_432,
    downloadUrl: '#minutes',
  },
];

export const FileListStates: Story = {
  render: () => (
    <Stack gap="lg">
      <FileList label="Attachments" files={files} />
      <FileList label="Attachments to edit" files={files.slice(0, 2)} onRemove={() => undefined} />
    </Stack>
  ),
};
