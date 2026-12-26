import {
  Button,
  Checkbox,
  ErrorSummary,
  Form,
  NumberField,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

function OpenAccount({ onSubmit }: { onSubmit: () => void }) {
  const [errors, setErrors] = useState<{ name: string; message: string }[]>([]);
  return (
    <Form
      aria-label="Open account"
      onSubmit={() => {
        onSubmit();
        setErrors([{ name: 'name', message: 'Enter an account name.' }]);
      }}
      summary={<ErrorSummary title="There is a problem" errors={errors} />}
    >
      <TextField
        name="name"
        label="Account name"
        value=""
        onChange={vi.fn()}
        isRequired
        error={errors[0]?.message}
      />
      <Button type="submit">Open</Button>
    </Form>
  );
}

function CreateHall() {
  const [seats, setSeats] = useState<number | null>(null);
  const [errors, setErrors] = useState<{ name: string; message: string }[]>([]);
  return (
    <Form
      aria-label="Create hall"
      onSubmit={() => {
        setErrors([{ name: 'seats', message: 'At most 50 seats.' }]);
      }}
      summary={<ErrorSummary title="There is a problem" errors={errors} />}
    >
      <NumberField
        name="seats"
        label="Seats"
        value={seats}
        onChange={setSeats}
        maxValue={50}
        testId="seats"
      />
    </Form>
  );
}

describe('ErrorSummary', () => {
  it('after a failed submit is announced, takes focus and lists each error', async () => {
    renderUi(<OpenAccount onSubmit={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    const summary = screen.getByRole('alert', { name: 'There is a problem' });
    expect(summary).toHaveFocus();
    expect(screen.getByRole('link', { name: 'Enter an account name.' })).toBeInTheDocument();
  });

  it('links each error to its field', async () => {
    renderUi(<OpenAccount onSubmit={vi.fn()} />);
    await userEvent.click(screen.getByRole('button', { name: 'Open' }));
    await userEvent.click(screen.getByRole('link', { name: 'Enter an account name.' }));
    expect(screen.getByRole('textbox', { name: 'Account name' })).toHaveFocus();
  });

  it('links the error of a group of checkboxes to the first one that can be used', async () => {
    renderUi(
      <Form
        aria-label="Roles"
        onSubmit={vi.fn()}
        summary={
          <ErrorSummary
            title="There is a problem"
            errors={[{ name: 'roles', message: 'Choose a role.' }]}
          />
        }
      >
        <Checkbox name="roles" label="Reader" isSelected isDisabled onChange={vi.fn()} />
        <Checkbox name="roles" label="Editor" isSelected={false} onChange={vi.fn()} />
        <Checkbox name="roles" label="Owner" isSelected={false} onChange={vi.fn()} />
      </Form>,
    );
    await userEvent.click(screen.getByRole('link', { name: 'Choose a role.' }));
    expect(screen.getByRole('checkbox', { name: 'Editor' })).toHaveFocus();
  });

  it('takes focus from a number field on Enter without an error of React', async () => {
    const consoleError = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    renderUi(<CreateHall />);

    await userEvent.type(screen.getByTestId('seats'), '9999{Enter}');

    await vi.waitFor(() => {
      expect(screen.getByRole('alert')).toHaveFocus();
    });
    expect(consoleError).not.toHaveBeenCalled();
    consoleError.mockRestore();
  });

  it('without errors renders nothing', () => {
    const { container } = renderUi(<ErrorSummary title="There is a problem" errors={[]} />);
    expect(container).toBeEmptyDOMElement();
  });
});
