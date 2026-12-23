import { ApiProblem } from '@moderato-dev/api';
import { UiProvider, type UiComponents } from '@moderato-dev/ui-contracts';
import { createMemoryHistory, createRoute, RouterProvider } from '@tanstack/react-router';
import { render, screen } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  ColorSchemeSelect,
  createAppRouter,
  createShellQueryClient,
  ProblemView,
  rootRoute,
  UnsavedChangesGuard,
} from '../src/index.js';
import { ShellContext, type ShellContextValue } from '../src/context.js';
import { EnvironmentBanner } from '../src/environment-banner.js';
import { createEnvironmentWatch } from '../src/environment.js';
import { defaultShellMessages } from '../src/messages.js';
import { PageNotFound } from '../src/page-not-found.js';
import { SessionExpiredDialog } from '../src/session-expired-dialog.js';
import { NewVersionBanner } from '../src/version-banner.js';

interface Props {
  testId?: string;
  children?: ReactNode;
  actions?: ReactNode;
  action?: ReactNode;
}
const box = ({ testId, children, actions, action }: Props) => (
  <div data-testid={testId}>
    {children}
    {actions}
    {action}
  </div>
);
const components = {
  Alert: box,
  Button: box,
  Dialog: ({ isOpen, ...props }: Props & { isOpen: boolean }) => (isOpen ? box(props) : null),
  EmptyState: box,
  Select: box,
  Text: box,
} as unknown as UiComponents;
const shell = {
  messages: defaultShellMessages,
  session: { subscribe: () => () => undefined, isExpired: () => true, signIn: vi.fn() },
} as unknown as ShellContextValue;

const show = (children: ReactNode) =>
  render(
    <ShellContext value={shell}>
      <UiProvider components={components} navigate={vi.fn()}>
        {children}
      </UiProvider>
    </ShellContext>,
  );

const newVersion = { subscribe: () => () => undefined, isNewVersionAvailable: () => true };

describe('What the shell renders itself has fixed test ids, so an app test needs no translated text', () => {
  it.each<[string, ReactNode, string[]]>([
    ['colour scheme', <ColorSchemeSelect />, ['color-scheme']],
    ['page not found', <PageNotFound />, ['page-not-found', 'page-not-found-home']],
    [
      'page problem',
      <ProblemView error={new ApiProblem(500, {})} onRetry={vi.fn()} />,
      ['problem', 'problem-retry'],
    ],
    [
      'new version',
      <NewVersionBanner watch={newVersion as never} refreshApp={vi.fn()} />,
      ['new-version', 'new-version-refresh'],
    ],
    [
      'environment',
      <EnvironmentBanner watch={createEnvironmentWatch({ name: 'Acceptance' })} />,
      ['environment-banner'],
    ],
    ['session expired', <SessionExpiredDialog />, ['session-expired', 'session-expired-sign-in']],
  ])('%s', (_, element, ids) => {
    show(element);
    for (const id of ids) {
      expect(screen.getByTestId(id)).toBeInTheDocument();
    }
  });

  it('unsaved changes', async () => {
    const form = createRoute({
      getParentRoute: () => rootRoute,
      path: 'form',
      component: () => <UnsavedChangesGuard when />,
    });
    const router = createAppRouter(rootRoute.addChildren([form]), createShellQueryClient(), {
      history: createMemoryHistory({ initialEntries: ['/form'] }),
    });
    show(<RouterProvider router={router} />);
    await vi.waitFor(() => {
      expect(router.state.status).toBe('idle');
    });

    void router.navigate({ to: '/' });

    expect(await screen.findByTestId('unsaved-changes')).toBeInTheDocument();
    expect(screen.getByTestId('unsaved-changes-stay')).toBeInTheDocument();
    expect(screen.getByTestId('unsaved-changes-leave')).toBeInTheDocument();
  });
});
