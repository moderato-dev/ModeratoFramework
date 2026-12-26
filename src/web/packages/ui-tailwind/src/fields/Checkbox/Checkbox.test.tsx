import { Checkbox, Form, Switch } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Checkbox and Switch', () => {
  it('a checkbox reports its new state', async () => {
    const onChange = vi.fn();
    renderUi(<Checkbox name="terms" label="I accept" isSelected={false} onChange={onChange} />);
    await userEvent.click(screen.getByRole('checkbox', { name: 'I accept' }));
    expect(onChange).toHaveBeenCalledWith(true);
  });

  it('the label of a checkbox selects that one, also when boxes share a name', async () => {
    const onReader = vi.fn();
    const onEditor = vi.fn();
    renderUi(
      <Form aria-label="Roles" onSubmit={vi.fn()}>
        <Checkbox name="roles" label="Reader" isSelected={false} onChange={onReader} />
        <Checkbox name="roles" label="Editor" isSelected={false} onChange={onEditor} />
      </Form>,
    );
    await userEvent.click(screen.getByText('Editor'));
    expect(onEditor).toHaveBeenCalledWith(true);
    expect(onReader).not.toHaveBeenCalled();
    expect(screen.getByRole('checkbox', { name: 'Reader' })).toBeInTheDocument();
  });

  it('an indeterminate checkbox is mixed', () => {
    renderUi(
      <Checkbox name="all" label="All" isSelected={false} isIndeterminate onChange={vi.fn()} />,
    );
    expect(screen.getByRole('checkbox', { name: 'All' })).toBePartiallyChecked();
  });

  it('a switch has the switch role', async () => {
    const onChange = vi.fn();
    renderUi(<Switch name="mail" label="Email" isSelected onChange={onChange} />);
    const toggle = screen.getByRole('switch', { name: 'Email' });
    expect(toggle).toBeChecked();
    await userEvent.click(toggle);
    expect(onChange).toHaveBeenCalledWith(false);
  });
});
