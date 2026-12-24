import { ApiProblem, createApiFetch, useApiMutation } from '@moderato-dev/api';
import { Button } from '@moderato-dev/ui-contracts/components';
import { render, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import {
  createShellQueryClient,
  FormProblem,
  parseRuntimeConfig,
  ProblemView,
  ShellProvider,
} from '../src/index.js';
import { appVersionHeader, createAppVersionWatch } from '../src/version.js';

const failedBy = (version: string, status = 409) =>
  Response.json(
    { status, detail: 'The name is taken.' },
    { status, headers: { [appVersionHeader]: version } },
  );

function SaveButton({ save }: { save: () => Promise<unknown> }) {
  const mutation = useApiMutation(save);
  return (
    <>
      <FormProblem error={mutation.error} title="Choose another name" testId="save-problem" />
      <Button
        testId="save"
        onPress={() => {
          mutation.mutate(undefined);
        }}
      >
        Save
      </Button>
      {mutation.error ? <ProblemView error={mutation.error} onRetry={vi.fn()} /> : null}
    </>
  );
}

async function save(answer: () => Promise<Response>) {
  const watch = createAppVersionWatch('2026.3.0');
  const refreshApp = vi.fn();
  const send = createApiFetch({
    baseUrl: 'http://localhost',
    fetch: answer,
    onProblem: (problem, _, response) => {
      watch.noteProblem(problem, response);
    },
  });
  render(
    <ShellProvider
      config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
      auth={false}
      queryClient={createShellQueryClient()}
      navigate={vi.fn()}
      versionWatch={watch}
      refreshApp={refreshApp}
      telemetry={vi.fn()}
    >
      <SaveButton save={() => send('/names')} />
    </ShellProvider>,
  );
  await userEvent.click(screen.getByTestId('save'));
  return { refreshApp, inForm: await screen.findByTestId('save-problem') };
}

describe('A call that fails while the server runs another version', () => {
  it('says the page is out of date instead of the normal error, in a form and on a page', async () => {
    const { inForm } = await save(() => Promise.resolve(failedBy('2026.3.1')));

    for (const problem of [inForm, screen.getByTestId('problem')]) {
      expect(problem).toHaveTextContent('This page is out of date');
      expect(problem).toHaveTextContent('Copy your work and refresh.');
      expect(problem).not.toHaveTextContent('The name is taken.');
      expect(problem).not.toHaveTextContent('Choose another name');
    }
    expect(screen.queryByTestId('problem-retry')).not.toBeInTheDocument();
  });

  it('refreshes only when the user asks', async () => {
    const { refreshApp } = await save(() => Promise.resolve(failedBy('2026.3.1')));
    expect(refreshApp).not.toHaveBeenCalled();

    await userEvent.click(screen.getByTestId('save-problem-refresh'));

    expect(refreshApp).toHaveBeenCalledTimes(1);
  });

  it('changes nothing while the versions are equal', async () => {
    const { inForm } = await save(() => Promise.resolve(failedBy('2026.3.0')));

    expect(inForm).toHaveTextContent('The name is taken.');
    expect(screen.getByTestId('problem')).toHaveTextContent('The name is taken.');
  });

  it('leaves an ended session to the session-expired dialog', async () => {
    const { inForm } = await save(() => Promise.resolve(failedBy('2026.3.1', 401)));

    expect(inForm).not.toHaveTextContent('This page is out of date');
  });

  it('leaves a network failure alone: no server answered', async () => {
    const { inForm } = await save(() => Promise.reject(new TypeError('Failed to fetch')));

    expect(inForm).toHaveTextContent('The server cannot be reached.');
  });
});

describe('The app version watch and a failed call', () => {
  it('never calls a local build out of date', () => {
    const watch = createAppVersionWatch(undefined);
    const problem = new ApiProblem(409, {});

    watch.noteProblem(problem, failedBy('2026.3.1'));

    expect(watch.isOutOfDate(problem)).toBe(false);
  });
});
