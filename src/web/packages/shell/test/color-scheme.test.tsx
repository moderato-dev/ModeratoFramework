import { UiProvider, type SelectProps, type UiComponents } from '@moderato-dev/ui-contracts';
import { act, render, renderHook, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ShellContext, type ShellContextValue } from '../src/context.js';
import {
  applyColorScheme,
  ColorSchemeSelect,
  defaultShellMessages,
  useColorScheme,
  watchColorScheme,
} from '../src/index.js';

const root = document.documentElement;

const components = {
  Select: ({ name, label, options, value, onChange }: SelectProps) => (
    <>
      <label htmlFor={name}>{label}</label>
      <select
        id={name}
        value={value ?? ''}
        onChange={(e) => {
          onChange(e.target.value);
        }}
      >
        {options.map((o) => (
          <option key={o.value} value={o.value}>
            {o.label}
          </option>
        ))}
      </select>
    </>
  ),
} as unknown as UiComponents;

afterEach(() => {
  localStorage.clear();
  delete root.dataset.colorScheme;
});

describe('The colour scheme', () => {
  it('follows the system until the user picks one', () => {
    const { result } = renderHook(() => useColorScheme());
    expect(result.current.colorScheme).toBe('system');
    expect(root.dataset.colorScheme).toBeUndefined();
  });

  it('applies a picked scheme to the document and remembers it', () => {
    const { result } = renderHook(() => useColorScheme());
    act(() => {
      result.current.setColorScheme('dark');
    });
    expect(result.current.colorScheme).toBe('dark');
    expect(root.dataset.colorScheme).toBe('dark');
    expect(renderHook(() => useColorScheme()).result.current.colorScheme).toBe('dark');
  });

  it('goes back to the system scheme', () => {
    const { result } = renderHook(() => useColorScheme());
    act(() => {
      result.current.setColorScheme('light');
    });
    act(() => {
      result.current.setColorScheme('system');
    });
    expect(root.dataset.colorScheme).toBeUndefined();
    expect(localStorage.length).toBe(0);
  });

  it('applies the remembered scheme before the app renders', () => {
    localStorage.setItem('moderato.colorScheme', 'dark');
    applyColorScheme();
    expect(root.dataset.colorScheme).toBe('dark');
  });

  it('follows a pick made in another tab once the app watches it', () => {
    const stop = watchColorScheme();
    try {
      const { result } = renderHook(() => useColorScheme());
      act(() => {
        localStorage.setItem('moderato.colorScheme', 'light');
        window.dispatchEvent(
          new StorageEvent('storage', { key: 'moderato.colorScheme', newValue: 'light' }),
        );
      });
      expect(result.current.colorScheme).toBe('light');
      expect(root.dataset.colorScheme).toBe('light');
    } finally {
      stop();
    }
  });

  it('goes back to the system scheme when another tab clears the storage', () => {
    const stop = watchColorScheme();
    try {
      localStorage.setItem('moderato.colorScheme', 'dark');
      const { result } = renderHook(() => useColorScheme());
      act(() => {
        localStorage.clear();
        window.dispatchEvent(new StorageEvent('storage', { key: null }));
      });
      expect(result.current.colorScheme).toBe('system');
      expect(root.dataset.colorScheme).toBeUndefined();
    } finally {
      stop();
    }
  });

  it('watches storage with one listener, however many switches are mounted', () => {
    const add = vi.spyOn(window, 'addEventListener');
    const stop = watchColorScheme();
    renderHook(() => useColorScheme());
    renderHook(() => useColorScheme());
    expect(add.mock.calls.filter(([type]) => type === 'storage')).toHaveLength(1);
    stop();
    add.mockRestore();
  });

  it('offers system, light and dark in the shell switch', async () => {
    const shell = { messages: defaultShellMessages } as ShellContextValue;
    render(
      <ShellContext value={shell}>
        <UiProvider components={components} navigate={vi.fn()}>
          <ColorSchemeSelect />
        </UiProvider>
      </ShellContext>,
    );
    const select = screen.getByRole('combobox', { name: 'Colour scheme' });
    expect([...select.querySelectorAll('option')].map((o) => o.textContent)).toEqual([
      'System',
      'Light',
      'Dark',
    ]);
    await userEvent.selectOptions(select, 'Dark');
    expect(root.dataset.colorScheme).toBe('dark');
  });
});
