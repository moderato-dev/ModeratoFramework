import type { FileFieldItem, FileFieldProps } from '@moderato-dev/ui-contracts';
import { FileField } from '@moderato-dev/ui-contracts/components';
import { fireEvent, screen, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

const pdf = new File(['%PDF'], 'plan.pdf', { type: 'application/pdf' });
const exe = new File(['MZ'], 'plan.exe');

function setup(props: Partial<FileFieldProps> = {}) {
  const callbacks = { onSelect: vi.fn(), onRemove: vi.fn(), onRetry: vi.fn(), onBlur: vi.fn() };
  renderUi(
    <FileField name="plan" label="Plan" files={[]} testId="plan" {...callbacks} {...props} />,
  );
  return { ...callbacks, input: screen.getByTestId('plan') };
}

const file = (values: Partial<FileFieldItem>): FileFieldItem => ({
  id: '1',
  name: 'plan.pdf',
  size: 1536,
  state: 'ready',
  ...values,
});

describe('FileField', () => {
  it('reports the chosen file, and the same file again', async () => {
    const { input, onSelect } = setup();
    await userEvent.upload(input, pdf);
    await userEvent.upload(input, pdf);
    expect(onSelect.mock.calls).toEqual([[[pdf]], [[pdf]]]);
  });

  it('shows the limits and offers only the types in the picker', () => {
    const { input } = setup({ types: ['pdf', 'png'], maxSize: 10 * 1024 * 1024, error: 'Add it.' });
    expect(input).toHaveAttribute('accept', '.pdf,.png');
    expect(input).toHaveAccessibleName('Plan');
    expect(input).toHaveAccessibleDescription('PDF, PNG · up to 10 MB Add it.');
    expect(input).toBeInvalid();
  });

  it('reports a dropped file of another type too: the caller refuses it', () => {
    const { input, onSelect } = setup({ types: ['pdf'] });
    fireEvent.change(input, { target: { files: [exe] } });
    expect(onSelect).toHaveBeenCalledWith([exe]);
  });

  it('shows the progress of an upload, and that the virus check is busy without a percentage', () => {
    setup({
      files: [
        file({ state: 'uploading', progress: 40 }),
        file({ id: '2', name: 'exits.pdf', state: 'checking' }),
      ],
      allowsMultiple: true,
    });
    expect(screen.getByRole('progressbar', { name: 'plan.pdf' })).toHaveAttribute('value', '40');
    expect(screen.getByRole('progressbar', { name: 'exits.pdf' })).not.toHaveAttribute('value');
    const [uploading, checking] = screen.getAllByTestId('plan-file');
    expect(uploading).toHaveAttribute('data-state', 'uploading');
    expect(checking).toHaveTextContent('Checking for viruses…');
  });

  it('announces the state of each file, not the percentage', () => {
    setup({ files: [file({ state: 'uploading', progress: 40 })] });
    expect(screen.getByText('plan.pdf: Uploading…')).toHaveAttribute('role', 'status');
  });

  it('shows why a file failed, and a retry only when that can help', async () => {
    const { onRetry } = setup({
      files: [
        file({ state: 'failed', error: 'Too large.' }),
        file({ id: '2', name: 'exits.pdf', state: 'failed', error: 'No network.', canRetry: true }),
      ],
    });
    expect(screen.getAllByTestId('plan-file')[0]).toHaveTextContent('Too large.');
    await userEvent.click(screen.getByTestId('plan-retry'));
    expect(onRetry).toHaveBeenCalledWith('2');
  });

  it('takes a file away', async () => {
    const { onRemove } = setup({ files: [file({})] });
    await userEvent.click(screen.getByRole('button', { name: 'Remove plan.pdf' }));
    expect(onRemove).toHaveBeenCalledWith('1');
  });

  it('is not left while the file picker is open: only the window loses the focus then', async () => {
    const { input, onBlur } = setup();
    await userEvent.tab();
    expect(input).toHaveFocus();
    fireEvent.blur(input);
    expect(onBlur).not.toHaveBeenCalled();
    await userEvent.tab();
    expect(onBlur).toHaveBeenCalledOnce();
  });

  it('read-only: shows the files without a way to change them', () => {
    renderUi(
      <FileField
        name="plan"
        label="Plan"
        files={[file({ previewUrl: '/preview' })]}
        onSelect={vi.fn()}
        onRemove={vi.fn()}
        isReadOnly
      />,
    );
    const list = screen.getByRole('list', { name: 'Plan' });
    expect(within(list).getByText('1.5 kB')).toBeVisible();
    expect(list.querySelector('img')).toHaveAttribute('src', '/preview');
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
  });
});
