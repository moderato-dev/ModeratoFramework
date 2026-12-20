import {
  Alert,
  Badge,
  Button,
  Card,
  DescriptionList,
  PageHeader,
  Progress,
  Spinner,
  useToast,
} from '@moderato-dev/ui-contracts';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { renderUi } from './render.js';

describe('Feedback', () => {
  it('a spinner is a polite status with its label', () => {
    renderUi(<Spinner label="Loading accounts" />);
    expect(screen.getByRole('status')).toHaveTextContent('Loading accounts');
  });

  it('progress is a labelled native progress bar', () => {
    renderUi(<Progress label="Upload" value={40} />);
    expect(screen.getByRole('progressbar', { name: 'Upload' })).toHaveAttribute('value', '40');
  });

  it.each([
    ['danger', 'alert'],
    ['warning', 'alert'],
    ['success', 'status'],
    ['info', 'status'],
  ] as const)('a %s alert has role %s', (tone, role) => {
    renderUi(<Alert tone={tone}>Message</Alert>);
    expect(screen.getByRole(role)).toHaveTextContent('Message');
  });

  it('a static alert is not a live region', () => {
    renderUi(
      <Alert tone="danger" live="off">
        Notice
      </Alert>,
    );
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('a badge shows its text', () => {
    renderUi(<Badge tone="success">open</Badge>);
    expect(screen.getByText('open')).toBeInTheDocument();
  });

  it('a toast appears in the notifications region and can be dismissed', async () => {
    function Notify() {
      const toast = useToast();
      return (
        <Button onPress={() => toast.show({ tone: 'success', title: 'Account renamed', timeout: 0 })}>Notify</Button>
      );
    }
    renderUi(<Notify />);
    await userEvent.click(screen.getByRole('button', { name: 'Notify' }));
    const region = await screen.findByRole('region', { name: 'Notifications' });
    expect(region).toHaveTextContent('Account renamed');
    await userEvent.click(screen.getByRole('button', { name: 'Dismiss' }));
    expect(screen.queryByText('Account renamed')).not.toBeInTheDocument();
  });
});

describe('Layout', () => {
  it('a page header is the h1 with breadcrumbs that mark the current page', () => {
    renderUi(<PageHeader title="Daily" breadcrumbs={[{ label: 'Accounts', to: '/accounts' }, { label: 'Daily' }]} />);
    expect(screen.getByRole('heading', { level: 1, name: 'Daily' })).toBeInTheDocument();
    const nav = screen.getByRole('navigation', { name: 'Breadcrumbs' });
    expect(nav).toContainElement(screen.getByRole('link', { name: 'Accounts' }));
    expect(screen.getAllByText('Daily')[0]).toHaveAttribute('aria-current', 'page');
  });

  it('a titled card is a region named by its heading', () => {
    renderUi(
      <Card title="Balance" headingLevel={3}>
        € 10
      </Card>,
    );
    expect(screen.getByRole('region', { name: 'Balance' })).toContainElement(screen.getByRole('heading', { level: 3 }));
  });

  it('a description list pairs terms and descriptions', () => {
    renderUi(<DescriptionList items={[{ term: 'IBAN', description: 'BE68' }]} />);
    expect(screen.getByRole('term')).toHaveTextContent('IBAN');
    expect(screen.getByRole('definition')).toHaveTextContent('BE68');
  });
});
