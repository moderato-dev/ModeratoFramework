import type { BreadcrumbLevel } from '@moderato-dev/ui-contracts';
import { Breadcrumb } from '@moderato-dev/ui-contracts/components';
import { screen, waitFor, within } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

const levels: readonly BreadcrumbLevel[] = [
  { id: 'tenant', kind: 'Organisation', label: 'Acme', href: '/t/acme/' },
  { id: 'workspace', kind: 'Workspace', label: 'Core' },
  { id: 'project', kind: 'Project', label: 'Studio' },
];
const options = [
  { id: 'studio', label: 'Studio' },
  { id: 'website', label: 'Website' },
];

it('names every level and marks the last one as the current', async () => {
  renderUi(<Breadcrumb levels={levels} testId="units" />);

  expect(screen.getByRole('navigation', { name: 'Where you are' })).toBe(
    screen.getByTestId('units'),
  );
  expect(screen.getByRole('link', { name: 'Organisation: Acme' })).toHaveAttribute(
    'href',
    '/t/acme/',
  );
  expect(await screen.findByRole('button', { name: 'Project: Studio' })).toHaveAttribute(
    'aria-current',
  );
  expect(screen.getByRole('button', { name: 'Workspace: Core' })).not.toHaveAttribute(
    'aria-current',
  );
});

it('says the state of a level', async () => {
  renderUi(
    <Breadcrumb levels={[{ id: 'a', kind: 'Project', label: 'Old', status: 'Archived' }]} />,
  );

  expect(
    await screen.findByRole('button', { name: /Project: Old\s*Archived/ }),
  ).toBeInTheDocument();
});

it('opens the list of a level, searches it and jumps, all with the keyboard', async () => {
  const user = userEvent.setup();
  const onSearch = vi.fn();
  const onSelect = vi.fn();
  renderUi(
    <Breadcrumb
      levels={levels}
      options={options}
      selectedId="studio"
      onSearch={onSearch}
      onSelect={onSelect}
      testId="units"
    />,
  );

  (await screen.findByTestId('units-project')).focus();
  await user.keyboard('{Enter}');
  expect(onSearch).toHaveBeenLastCalledWith('project', '');
  expect(screen.getByTestId('units-project-search')).toHaveFocus();
  expect(screen.getByRole('menuitemradio', { name: 'Studio' })).toHaveAttribute(
    'aria-checked',
    'true',
  );

  await user.keyboard('web');
  expect(onSearch).toHaveBeenLastCalledWith('project', 'web');
  await user.keyboard('{ArrowDown}{ArrowDown}{Enter}');
  expect(onSelect).toHaveBeenCalledWith('project', 'website');
});

it('goes up to the unit that is already chosen on a higher level', async () => {
  const user = userEvent.setup();
  const onSelect = vi.fn();
  renderUi(
    <Breadcrumb
      levels={levels}
      options={[{ id: 'core', label: 'Core' }]}
      selectedId="core"
      onSelect={onSelect}
      testId="units"
    />,
  );

  await user.click(await screen.findByTestId('units-workspace'));
  await user.click(screen.getByTestId('units-workspace-option-core'));

  expect(onSelect).toHaveBeenCalledWith('workspace', 'core');
});

it('marks the current unit in the list', async () => {
  const user = userEvent.setup();
  renderUi(<Breadcrumb levels={levels} options={options} selectedId="studio" testId="units" />);

  await user.click(await screen.findByTestId('units-project'));

  expect(screen.getByTestId('units-project-option-studio')).toHaveAttribute('aria-checked', 'true');
});

it('closes with Escape without a jump and gives the focus back', async () => {
  const user = userEvent.setup();
  const onSelect = vi.fn();
  renderUi(
    <Breadcrumb
      levels={levels}
      options={options}
      selectedId="studio"
      onSelect={onSelect}
      testId="units"
    />,
  );
  await user.click(await screen.findByTestId('units-project'));

  await user.keyboard('{Escape}');

  expect(screen.queryByTestId('units-project-search')).toBeNull();
  expect(onSelect).not.toHaveBeenCalled();
  await waitFor(() => {
    expect(screen.getByTestId('units-project')).toHaveFocus();
  });
});

it('clears the search text with the first Escape and closes with the second, without a jump', async () => {
  const user = userEvent.setup();
  const onSelect = vi.fn();
  renderUi(
    <Breadcrumb
      levels={levels}
      options={options}
      selectedId="studio"
      onSelect={onSelect}
      testId="units"
    />,
  );
  await user.click(await screen.findByTestId('units-project'));
  await user.keyboard('st{ArrowDown}');

  await user.keyboard('{Escape}');
  expect(screen.getByTestId('units-project-search')).toHaveValue('');

  await user.keyboard('{Escape}');
  expect(screen.queryByTestId('units-project-search')).toBeNull();
  expect(onSelect).not.toHaveBeenCalled();
});

it('reaches the levels in between through the button with three dots', async () => {
  const user = userEvent.setup();
  const onSearch = vi.fn();
  renderUi(<Breadcrumb levels={levels} options={options} onSearch={onSearch} testId="units" />);

  await user.click(await screen.findByRole('button', { name: 'Show the levels in between' }));
  await user.click(screen.getByTestId('units-more-workspace'));

  expect(onSearch).toHaveBeenCalledWith('workspace', '');
  expect(screen.getByTestId('units-more-workspace-search')).toHaveFocus();
});

it.each([
  ['nothing found', {}, 'Nothing found'],
  ['loading', { isLoading: true }, 'Loading…'],
  ['an error', { error: 'No connection' }, 'No connection'],
  ['more than shown', { options, hasMore: true }, 'There are more: type to search'],
])('announces %s in the list', async (_, props, text) => {
  const user = userEvent.setup();
  renderUi(<Breadcrumb levels={levels} testId="units" {...props} />);

  await user.click(await screen.findByTestId('units-project'));

  expect(within(screen.getByRole('dialog')).getByRole('status')).toHaveTextContent(text);
});
