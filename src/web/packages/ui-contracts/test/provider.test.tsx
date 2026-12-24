import { render, renderHook } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import {
  contractNames,
  defaultUiMessages,
  UiProvider,
  useToast,
  useUiEnvironment,
} from '../src/index.js';
import * as components from '../src/components.js';

describe('UiProvider', () => {
  it('is required by an adapter component, which says so', () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(() => renderHook(() => useUiEnvironment())).toThrow(/UiProvider/);
  });

  it('exposes navigation and messages to adapters, English by default', () => {
    const navigate = vi.fn();
    const { result } = renderHook(() => useUiEnvironment(), {
      wrapper: ({ children }) => <UiProvider navigate={navigate}>{children}</UiProvider>,
    });

    result.current.navigate('/accounts');

    expect(navigate).toHaveBeenCalledWith('/accounts');
    expect(result.current.messages.pagination.next).toBe(defaultUiMessages.pagination.next);
  });

  it('merges partial message overrides with the defaults', () => {
    const { result } = renderHook(() => useUiEnvironment(), {
      wrapper: ({ children }) => (
        <UiProvider navigate={vi.fn()} messages={{ pagination: { next: 'Volgende' } }}>
          {children}
        </UiProvider>
      ),
    });

    expect(result.current.messages.pagination.next).toBe('Volgende');
    expect(result.current.messages.pagination.previous).toBe(defaultUiMessages.pagination.previous);
  });
});

describe('useToast', () => {
  it('fails with a clear message outside the adapter toast provider', () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const Probe = () => {
      useToast();
      return null;
    };
    expect(() => render(<Probe />)).toThrow(/ToastProvider/);
  });
});

describe('contractNames', () => {
  it('lists every contract component once', () => {
    expect(new Set(contractNames).size).toBe(contractNames.length);
  });

  it('is what the ./components export has, so the binding and the types know the same contracts', () => {
    expect(Object.keys(components).sort()).toEqual([...contractNames].sort());
  });
});
