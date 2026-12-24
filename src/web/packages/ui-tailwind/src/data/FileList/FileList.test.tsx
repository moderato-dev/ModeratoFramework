import { FileList } from '@moderato-dev/ui-contracts/components';
import { screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';
import { formatFileSize } from './file-size.js';

const files = [
  { id: '1', name: 'plan.pdf', size: 2_411_724, downloadUrl: '/api/events/42/floorplan' },
  { id: '2', name: 'hall.png', size: 900, downloadUrl: '/api/hall', previewUrl: '/api/hall' },
];

describe('FileList', () => {
  it('names the list and links each file to its download', () => {
    renderUi(<FileList label="Attachments" files={files} />);
    const list = screen.getByRole('list', { name: 'Attachments' });
    const link = within(list).getByRole('link', { name: 'plan.pdf' });
    expect(link).toHaveAttribute('href', '/api/events/42/floorplan');
    expect(link).toHaveAttribute('download', 'plan.pdf');
    expect(within(list).getAllByRole('listitem')[0]).toHaveTextContent('2.3 MB');
  });

  it('shows a small image, or the type of a file without one', () => {
    renderUi(<FileList label="Attachments" files={files} testId="files" />);
    const [plan, hall] = screen.getAllByTestId('files-file');
    expect(plan).toHaveTextContent('PDF');
    expect(hall?.querySelector('img')).toHaveAttribute('src', '/api/hall');
  });

  it('has a remove button per file only when the caller can remove', async () => {
    const onRemove = vi.fn();
    const { rerender } = renderUi(<FileList label="Attachments" files={files} />);
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
    rerender(<></>);
    renderUi(<FileList label="Attachments" files={files} onRemove={onRemove} />);
    await userEvent.click(screen.getByRole('button', { name: 'Remove hall.png' }));
    expect(onRemove).toHaveBeenCalledWith('2');
  });

  it.each([
    [0, 'en', '0 byte'],
    [1536, 'en', '1.5 kB'],
    [1536, 'nl', '1,5 kB'],
    [10 * 1024 ** 2, 'en', '10 MB'],
    [3 * 1024 ** 4, 'en', '3,072 GB'],
  ])('writes %d bytes in %s as %s', (bytes, locale, text) => {
    expect(formatFileSize(bytes, locale)).toBe(text);
  });
});
