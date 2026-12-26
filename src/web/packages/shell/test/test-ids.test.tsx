import { ApiProblem } from '@moderato-dev/api';
import { UiProvider } from '@moderato-dev/ui-contracts';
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
  type User,
} from '../src/index.js';
import { AuthContext, ShellContext, type ShellContextValue } from '../src/context.js';
import { EnvironmentBanner } from '../src/environment-banner.js';
import { createEnvironmentWatch } from '../src/environment.js';
import { defaultShellMessages } from '../src/messages.js';
import { LockScreen } from '../src/lock-screen.js';
import { OutOfDateProblem } from '../src/out-of-date-problem.js';
import { PageNotFound } from '../src/page-not-found.js';
import { SessionExpiredDialog } from '../src/session-expired-dialog.js';
import { StepUpDialog } from '../src/step-up-dialog.js';
import { appVersionHeader, createAppVersionWatch } from '../src/version.js';
import { NewVersionBanner } from '../src/version-banner.js';

const version = createAppVersionWatch('2026.3.0');
version.observe(new Response(null, { headers: { [appVersionHeader]: '2026.3.1' } }));

const stepUpQuestion = { stepUp: 'again', scheme: undefined, reason: undefined };

const shell = {
  messages: defaultShellMessages,
  session: {
    subscribe: () => () => undefined,
    isExpired: () => true,
    signIn: vi.fn(),
    unlock: vi.fn(),
    stepUp: {
      subscribe: () => () => undefined,
      question: () => stepUpQuestion,
    },
  },
  version,
  refreshApp: vi.fn(),
} as unknown as ShellContextValue;

const show = (children: ReactNode) =>
  render(
    <ShellContext value={shell}>
      <UiProvider navigate={vi.fn()}>{children}</UiProvider>
    </ShellContext>,
  );

describe('What the shell renders itself has fixed test ids, so an app test needs no translated text', () => {
  it.each<[string, ReactNode, string[]]>([
    ['colour scheme', <ColorSchemeSelect />, ['color-scheme']],
    ['page not found', <PageNotFound />, ['page-not-found', 'page-not-found-home']],
    [
      'page problem',
      <ProblemView error={new ApiProblem(500, {})} onRetry={vi.fn()} />,
      ['problem', 'problem-retry'],
    ],
    ['new version', <NewVersionBanner />, ['new-version', 'new-version-refresh']],
    ['out-of-date page', <OutOfDateProblem />, ['problem', 'problem-refresh']],
    [
      'environment',
      <EnvironmentBanner watch={createEnvironmentWatch({ name: 'Acceptance' })} />,
      ['environment-banner'],
    ],
    ['session expired', <SessionExpiredDialog />, ['session-expired', 'session-expired-sign-in']],
    ['step-up', <StepUpDialog />, ['step-up', 'step-up-sign-in', 'step-up-cancel']],
    [
      'screen lock',
      <AuthContext value={{ user: {} as User, logout: vi.fn() }}>
        <LockScreen />
      </AuthContext>,
      ['screen-lock', 'screen-lock-sign-in', 'screen-lock-sign-out'],
    ],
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
