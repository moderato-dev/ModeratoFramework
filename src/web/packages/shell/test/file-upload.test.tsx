import { FileUploadField, FileUploadsField, bindField, configureApi } from '../src/index.js';
import { Button, Form } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createShellQueryClient, parseRuntimeConfig, ShellProvider } from '../src/index.js';

const path = '/api/events/42/floorplan/upload/';
const root = '/api/events/42/floorplan/upload';
const png = (name = 'plan.png') => new File(['image'], name);

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': status < 400 ? 'application/json' : 'application/problem+json' },
  });

type Route = () => Response | Promise<Response>;
const requests: string[] = [];
let routes: Record<string, Route>;
let started = 0;

beforeEach(() => {
  requests.length = 0;
  started = 0;
  routes = {
    start: () => json({ fileId: `file-${++started}`, location: null, headers: {} }),
    content: () => json({ fileId: `file-${started}`, state: 'Scanning', hasPreview: false }),
    status: () => json({ fileId: `file-${started}`, state: 'Clean', hasPreview: true }),
  };
  configureApi({
    baseUrl: 'http://localhost/',
    fetch: async ({ method, url }) => {
      const { pathname } = new URL(url);
      requests.push(`${method} ${pathname}`);
      const step = pathname === root ? 'start' : method === 'PUT' ? 'content' : 'status';
      return routes[step]!();
    },
  });
});

const inShell = (children: React.ReactNode) => (
  <ShellProvider
    config={parseRuntimeConfig({ apiBaseUrl: 'http://localhost' })}
    auth={false}
    queryClient={createShellQueryClient()}
    navigate={vi.fn()}
    telemetry={vi.fn()}
  >
    {children}
  </ShellProvider>
);

function PlanForm() {
  const form = useForm({ defaultValues: { fileId: null as string | null } });
  return (
    <Form aria-label="Plan" onSubmit={() => undefined}>
      <form.Field name="fileId">
        {(field) => (
          <FileUploadField
            label="Plan"
            path={path}
            types={['pdf', 'png']}
            maxSize={1000}
            testId="plan"
            {...bindField<string | null>(field)}
          />
        )}
      </form.Field>
      <form.Subscribe selector={(state) => state.values.fileId}>
        {(value) => <output data-testid="value">{JSON.stringify(value)}</output>}
      </form.Subscribe>
      <Button
        testId="reset"
        onPress={() => {
          form.reset();
        }}
      >
        Reset
      </Button>
    </Form>
  );
}

const value = () => screen.getByTestId('value').textContent;
const state = () => screen.queryByTestId('plan-file')?.dataset['state'];
const choose = (...files: File[]) =>
  userEvent.upload(screen.getByTestId('plan'), files, { applyAccept: false });
const isReady = () =>
  waitFor(
    () => {
      expect(state()).toBe('ready');
    },
    { timeout: 4000 },
  );

describe('FileUploadField', () => {
  it('uploads, waits for the virus check and only then gives the file ID to the form', async () => {
    render(inShell(<PlanForm />));
    expect(value()).toBe('null');

    await choose(png());
    await waitFor(() => {
      expect(state()).toBe('checking');
    });
    expect(value()).toBe('""');
    await isReady();

    expect(value()).toBe('"file-1"');
    expect(requests).toEqual([`POST ${root}`, `PUT ${root}/file-1/content`, `GET ${root}/file-1`]);
    expect(screen.getByTestId('plan-preview')).toHaveAttribute(
      'src',
      `http://localhost${root}/file-1/preview`,
    );
  });

  it.each([
    ['plan.exe', 5, 'This type of file is not accepted.'],
    ['plan', 5, 'This type of file is not accepted.'],
    ['plan.PNG', 1001, 'This file is too large.'],
    ['plan.pdf', 0, 'This file is empty.'],
  ])('refuses %s of %d bytes without sending it', async (name, size, error) => {
    render(inShell(<PlanForm />));
    await choose(new File(['x'.repeat(size)], name));
    expect(screen.getByTestId('plan-file')).toHaveTextContent(error);
    expect(screen.queryByTestId('plan-retry')).not.toBeInTheDocument();
    expect(value()).toBe('""');
    expect(requests).toEqual([]);
  });

  it.each([
    ['Infected', 'This file contains a virus and cannot be used.', false],
    ['ScanFailed', 'The virus check gave no answer. Try again.', true],
  ])('%s: says so and keeps the file out of the form', async (verdict, error, canRetry) => {
    routes['content'] = () => json({ fileId: 'file-1', state: verdict, hasPreview: false });
    render(inShell(<PlanForm />));
    await choose(png());
    expect(await screen.findByText(error)).toBeVisible();
    expect(screen.queryAllByTestId('plan-retry')).toHaveLength(canRetry ? 1 : 0);
    expect(value()).toBe('""');
  });

  it('shows the answer of the server, and a retry starts a new upload', async () => {
    const accept = routes['content']!;
    routes['content'] = () =>
      json({ status: 409, code: 'files.already-uploaded', detail: 'Already there.' }, 409);
    render(inShell(<PlanForm />));
    await choose(png());
    expect(await screen.findByText('Already there.')).toBeVisible();

    routes['content'] = accept;
    await userEvent.click(screen.getByTestId('plan-retry'));
    await isReady();
    expect(value()).toBe('"file-2"');
  });

  it('keeps waiting for the virus check when a question about it fails', async () => {
    const clean = routes['status']!;
    let asked = 0;
    routes['status'] = () => (++asked === 1 ? json({ status: 503 }, 503) : clean());
    render(inShell(<PlanForm />));
    await choose(png());
    await isReady();
    expect(asked).toBe(2);
  });

  it('replaces the file, removes it, and starts empty after a reset of the form', async () => {
    routes['content'] = () =>
      json({ fileId: `file-${started}`, state: 'Clean', hasPreview: false });
    render(inShell(<PlanForm />));
    await choose(png());
    await isReady();
    await choose(png('other.png'));
    await waitFor(() => {
      expect(value()).toBe('"file-2"');
    });
    expect(screen.getAllByTestId('plan-file')).toHaveLength(1);

    await userEvent.click(screen.getByTestId('plan-remove'));
    expect(value()).toBe('null');

    await choose(png());
    await isReady();
    await userEvent.click(screen.getByTestId('reset'));
    expect(screen.queryByTestId('plan-file')).not.toBeInTheDocument();
    expect(value()).toBe('null');
  });

  it('forgets a file that is taken away while it is sent', async () => {
    let answer: (response: Response) => void = () => undefined;
    routes['content'] = () =>
      new Promise((resolve) => {
        answer = resolve;
      });
    render(inShell(<PlanForm />));
    await choose(png());
    await waitFor(() => {
      expect(requests).toHaveLength(2);
    });
    await userEvent.click(screen.getByTestId('plan-remove'));
    answer(json({ fileId: 'file-1', state: 'Clean', hasPreview: false }));
    await Promise.resolve();
    expect(value()).toBe('null');
  });
});

describe('FileUploadsField', () => {
  it('gives one entry per file, empty for a file that is refused', async () => {
    routes['content'] = () =>
      json({ fileId: `file-${started}`, state: 'Clean', hasPreview: false });
    const onChange = vi.fn();
    render(
      inShell(
        <FileUploadsField
          name="files"
          label="Files"
          path={path}
          types={['png']}
          testId="plan"
          value={[]}
          onChange={onChange}
        />,
      ),
    );
    await choose(png(), new File(['MZ'], 'virus.exe'));
    await waitFor(() => {
      expect(onChange).toHaveBeenLastCalledWith(['file-1', '']);
    });
  });
});
