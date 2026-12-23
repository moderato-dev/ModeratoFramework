import { ApiProblem } from '@moderato-dev/api';
import { createI18n, defineNamespace, I18nProvider } from '@moderato-dev/i18n';
import { UiProvider, type UiComponents } from '@moderato-dev/ui-contracts';
import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { ShellContext, type ShellContextValue } from '../src/context.js';
import { ProblemView } from '../src/problem-view.js';
import { defaultShellMessages } from '../src/messages.js';
import { testComponents } from './ui.js';

const components = {
  ...testComponents,
  Alert: ({ title, children }: { title: string; children: unknown }) => (
    <div role="alert">
      <h2>{title}</h2>
      {children as never}
    </div>
  ),
  Text: ({ children }: { children: unknown }) => <p>{children as never}</p>,
} as unknown as UiComponents;

const shell = { messages: defaultShellMessages } as unknown as ShellContextValue;

async function renderProblem(error: unknown) {
  const i18n = await createI18n({
    language: 'en',
    namespaces: [
      defineNamespace('accounts', {
        en: () => ({ 'accounts.max-reached': 'You can have at most {max, number} accounts.' }),
      }),
    ],
  });
  render(
    <I18nProvider i18n={i18n}>
      <UiProvider components={components} navigate={vi.fn()}>
        <ShellContext.Provider value={shell}>
          <ProblemView error={error} onRetry={vi.fn()} />
        </ShellContext.Provider>
      </UiProvider>
    </I18nProvider>,
  );
}

describe('ProblemView for a business error', () => {
  it('formats a business error from its message key and parameters', async () => {
    await renderProblem(
      new ApiProblem(409, {
        detail: 'Backend text',
        messageKey: 'accounts.max-reached',
        parameters: { max: 1000 },
      }),
    );
    expect(screen.getByText('You can have at most 1,000 accounts.')).toBeInTheDocument();
  });

  it('falls back to the detail when the key is unknown', async () => {
    await renderProblem(
      new ApiProblem(409, { detail: 'Backend text', messageKey: 'other.unknown' }),
    );
    expect(screen.getByText('Backend text')).toBeInTheDocument();
  });

  it('falls back to the title without a detail', async () => {
    await renderProblem(new ApiProblem(409, { title: 'Conflict' }));
    expect(screen.getByText('Conflict')).toBeInTheDocument();
  });
});

describe('ProblemView for other problems', () => {
  it('formats a validation error without field messages from its message key', async () => {
    await renderProblem(
      new ApiProblem(400, {
        errors: { name: ['Required'] },
        messageKey: 'accounts.max-reached',
        parameters: { max: 5 },
      }),
    );
    expect(screen.getByText('You can have at most 5 accounts.')).toBeInTheDocument();
  });

  it('shows the detail without an I18nProvider', () => {
    render(
      <UiProvider components={components} navigate={vi.fn()}>
        <ShellContext.Provider value={shell}>
          <ProblemView
            error={
              new ApiProblem(409, { detail: 'Backend text', messageKey: 'accounts.max-reached' })
            }
          />
        </ShellContext.Provider>
      </UiProvider>,
    );
    expect(screen.getByText('Backend text')).toBeInTheDocument();
  });
});
