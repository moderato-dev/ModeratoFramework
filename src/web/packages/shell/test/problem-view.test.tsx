import { ApiProblem } from '@moderato-dev/api';
import { createI18n, defineNamespace, I18nProvider } from '@moderato-dev/i18n';
import { UiProvider } from '@moderato-dev/ui-contracts';
import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { ShellContext, type ShellContextValue } from '../src/context.js';
import { ProblemView } from '../src/problem-view.js';
import { defaultShellMessages } from '../src/messages.js';
import { createAppVersionWatch } from '../src/version.js';

const shell = {
  messages: defaultShellMessages,
  version: createAppVersionWatch(undefined),
} as unknown as ShellContextValue;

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
      <UiProvider navigate={vi.fn()}>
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

describe('ProblemView for a user over the rate limit', () => {
  const limited = (headers: HeadersInit, body?: unknown) =>
    ApiProblem.from(429, body, new Response(null, { status: 429, headers }));

  it.each([
    ['42', 'Too many requests. Wait 42 seconds and try again.'],
    ['1', 'Too many requests. Wait 2 seconds and try again.'],
    ['600', 'Too many requests. Wait 10 minutes and try again.'],
  ])('says when to try again for Retry-After %s', async (retryAfter, text) => {
    await renderProblem(
      limited({ 'Retry-After': retryAfter }, { status: 429, title: 'Too Many Requests' }),
    );
    expect(screen.getByText(text)).toBeInTheDocument();
    expect(screen.getByTestId('problem-retry')).toBeInTheDocument();
  });

  it('says so for a gateway without a problem body or a time', async () => {
    await renderProblem(limited({}));
    expect(screen.getByText('Too many requests. Wait a moment and try again.')).toBeInTheDocument();
  });

  it('keeps the text of a limit with its own message key', async () => {
    await renderProblem(
      limited({}, { status: 429, messageKey: 'accounts.max-reached', parameters: { max: 5 } }),
    );
    expect(screen.getByText('You can have at most 5 accounts.')).toBeInTheDocument();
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
      <UiProvider navigate={vi.fn()}>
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
