import { UiProvider } from '@moderato-dev/ui-contracts';
import { render, type RenderResult } from '@testing-library/react';
import type { ReactElement } from 'react';
import { vi } from 'vitest';

/** Renders through the contracts, as a feature would: bound to this package (vitest.config.ts). */
export function renderUi(ui: ReactElement): RenderResult & { navigate: ReturnType<typeof vi.fn> } {
  const navigate = vi.fn();
  return { ...render(<UiProvider navigate={navigate}>{ui}</UiProvider>), navigate };
}
