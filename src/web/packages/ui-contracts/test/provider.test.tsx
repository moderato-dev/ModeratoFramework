import { render, renderHook, screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  Button,
  contractNames,
  defaultUiMessages,
  Table,
  UiProvider,
  useToast,
  useUiEnvironment,
  type ButtonProps,
  type TableProps,
  type UiComponents,
} from '../src/index.js';

const FakeButton = ({ children, onPress, testId }: ButtonProps) => (
  <button type="button" data-testid={testId} onClick={onPress}>
    fake:{children}
  </button>
);

function FakeTable<T>({ rows, columns, getRowId, caption }: TableProps<T>) {
  return (
    <table>
      <caption>{caption}</caption>
      <tbody>
        {rows.map((row) => (
          <tr key={getRowId(row)}>
            {columns.map((c) => (
              <td key={c.id}>{c.cell(row)}</td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  );
}

const adapter = { Button: FakeButton, Table: FakeTable } as Partial<UiComponents> as UiComponents;

function renderWith(ui: ReactNode, navigate = vi.fn()) {
  return render(
    <UiProvider components={adapter} navigate={navigate}>
      {ui}
    </UiProvider>,
  );
}

describe('UiProvider', () => {
  it('renders the adapter implementation of a contract component', async () => {
    const onPress = vi.fn();
    renderWith(
      <Button onPress={onPress} testId="save">
        Save
      </Button>,
    );

    await userEvent.click(screen.getByTestId('save'));

    expect(screen.getByTestId('save')).toHaveTextContent('fake:Save');
    expect(onPress).toHaveBeenCalledOnce();
  });

  it('keeps generic contracts typed (Table rows)', () => {
    renderWith(
      <Table
        caption="Accounts"
        rows={[{ id: 'a1', name: 'Checking' }]}
        getRowId={(r) => r.id}
        columns={[{ id: 'name', header: 'Name', cell: (r) => r.name }]}
      />,
    );

    expect(screen.getByRole('table', { name: 'Accounts' })).toHaveTextContent('Checking');
  });

  it('fails with a clear message when no adapter is provided', () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(() => render(<Button>Save</Button>)).toThrow(/UiProvider/);
  });

  it('fails with a clear message when the adapter lacks a component', () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    expect(() =>
      renderWith(<Table caption="x" rows={[]} getRowId={() => ''} columns={[]} />),
    ).not.toThrow();
    const partial = { Button: FakeButton } as Partial<UiComponents> as UiComponents;
    expect(() =>
      render(
        <UiProvider components={partial} navigate={vi.fn()}>
          <Table caption="x" rows={[]} getRowId={() => ''} columns={[]} />
        </UiProvider>,
      ),
    ).toThrow(/does not implement 'Table'/);
  });

  it('exposes navigation and messages to adapters, English by default', () => {
    const navigate = vi.fn();
    const { result } = renderHook(() => useUiEnvironment(), {
      wrapper: ({ children }) => (
        <UiProvider components={adapter} navigate={navigate}>
          {children}
        </UiProvider>
      ),
    });

    result.current.navigate('/accounts');

    expect(navigate).toHaveBeenCalledWith('/accounts');
    expect(result.current.messages.pagination.next).toBe(defaultUiMessages.pagination.next);
  });

  it('merges partial message overrides with the defaults', () => {
    const { result } = renderHook(() => useUiEnvironment(), {
      wrapper: ({ children }) => (
        <UiProvider
          components={adapter}
          navigate={vi.fn()}
          messages={{ pagination: { next: 'Volgende' } }}
        >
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
    expect(() => renderWith(<Probe />)).toThrow(/ToastProvider/);
  });
});

describe('contractNames', () => {
  it('lists every contract component once', () => {
    expect(new Set(contractNames).size).toBe(contractNames.length);
    expect(contractNames).toContain('Button');
    expect(contractNames).toContain('ErrorSummary');
  });
});
