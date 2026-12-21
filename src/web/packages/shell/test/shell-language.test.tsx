import { createI18n } from '@moderato-dev/i18n';
import type { UiComponents } from '@moderato-dev/ui-contracts';
import { act, render, screen } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  createShellQueryClient,
  parseRuntimeConfig,
  ShellProvider,
  useShell,
} from '../src/index.js';
import { defaultShellMessages } from '../src/messages.js';
import { followDocumentLanguage, shellMessagesOf } from '../src/shell-i18n.js';
import { testComponents } from './ui.js';

const i18nIn = (language: string) => createI18n({ language, baseLanguage: 'en', namespaces: [] });

describe('The shell texts', () => {
  it('come from the shell namespace in the language of the app', async () => {
    const messages = shellMessagesOf(await i18nIn('nl'));

    expect(messages.newVersion.refresh).toBe('Vernieuwen');
    expect(messages.error.reference('abc')).toBe('Referentie: abc');
  });

  it('fall back to the English defaults in a language the shell has no texts for', async () => {
    const messages = shellMessagesOf(await i18nIn('de'));

    expect(JSON.stringify(messages)).toBe(JSON.stringify(defaultShellMessages));
    expect(messages.error.reference('abc')).toBe('Reference: abc');
  });
});

const components = {
  ...testComponents,
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

describe('The shell provider', () => {
  function Refresh() {
    return <p>{useShell().messages.newVersion.refresh}</p>;
  }

  it('shows the shell texts in the app language and follows a change, without the app listing them', async () => {
    const i18n = await i18nIn('en');
    render(
      <ShellProvider
        config={parseRuntimeConfig({ apiBaseUrl: '/api' })}
        auth={false}
        queryClient={createShellQueryClient()}
        components={components}
        navigate={vi.fn()}
        i18n={i18n}
      >
        <Refresh />
      </ShellProvider>,
    );
    expect(screen.getByText('Refresh')).toBeInTheDocument();

    await act(() => i18n.changeLanguage('nl'));

    expect(screen.getByText('Vernieuwen')).toBeInTheDocument();
  });
});

describe('The document language', () => {
  it('follows the language of the app, also after a change', async () => {
    const i18n = await i18nIn('en');
    const root = document.createElement('html');

    followDocumentLanguage(i18n, root);
    expect(root.lang).toBe('en');

    await i18n.changeLanguage('nl');
    expect(root.lang).toBe('nl');
  });
});
