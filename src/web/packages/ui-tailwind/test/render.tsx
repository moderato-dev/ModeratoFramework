import { ToastProvider, UiProvider } from '@moderato-dev/ui-contracts';
import { render, type RenderResult } from '@testing-library/react';
import type { ReactElement } from 'react';
import { vi } from 'vitest';
import { tailwindComponents } from '../src/index.js';

/** Renders through the contracts, as a feature would: UiProvider with this adapter. */
export function renderUi(ui: ReactElement): RenderResult & { navigate: ReturnType<typeof vi.fn> } {
  const navigate = vi.fn();
  const result = render(
    <UiProvider components={tailwindComponents} navigate={navigate}>
      <ToastProvider>{ui}</ToastProvider>
    </UiProvider>,
  );
  return { ...result, navigate };
}
