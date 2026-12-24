import { UiProvider } from '@moderato-dev/ui-contracts';
import { ToastProvider } from '@moderato-dev/ui-contracts/components';
import { render, type RenderResult } from '@testing-library/react';
import type { ReactElement } from 'react';
import { vi } from 'vitest';

/** Renders through the contracts, as a feature would: bound to this adapter (vitest.config.ts). */
export function renderUi(ui: ReactElement): RenderResult & { navigate: ReturnType<typeof vi.fn> } {
  const navigate = vi.fn();
  const result = render(
    <UiProvider navigate={navigate}>
      <ToastProvider>{ui}</ToastProvider>
    </UiProvider>,
  );
  return { ...result, navigate };
}
