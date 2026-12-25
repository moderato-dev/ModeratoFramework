import { createI18n, defineNamespace } from '@moderato-dev/i18n';
import { useQuery } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import {
  appFetch,
  lazyPage,
  platformSettings,
  SecretSettingField,
  tenantSettings,
  useNavigation,
  useSettingChoice,
  useSettingField,
  type SettingOrigin,
  type SettingsSection,
} from '../src/index.js';
import { testApp } from '../src/testing.js';

function OrdersSection() {
  const { data } = useQuery({
    queryKey: ['order-settings'],
    queryFn: () => appFetch<{ seats: number }>('/api/orders/settings'),
  });
  return <p data-testid="orders-section">{data?.seats}</p>;
}

const loadMail = vi.fn(() => Promise.resolve({ Mail: () => <p data-testid="mail-section" /> }));

const orders: SettingsSection = {
  id: 'orders',
  label: 'Orders',
  labelKey: 'settings.orders',
  namespace: 'orders',
  description: { label: 'Seats per order', labelKey: 'settings.orders.help' },
  permission: 'orders.settings.manage-tenant',
  component: lazyPage(() => Promise.resolve({ OrdersSection }), 'OrdersSection'),
};
const mail: SettingsSection = {
  id: 'mail',
  label: 'E-mail',
  permission: (granted) => granted.has('mail.settings.manage-tenant'),
  component: lazyPage(loadMail, 'Mail'),
};
const features = [tenantSettings([orders, mail]), platformSettings([mail])];

const ordersMessages = defineNamespace('orders', {
  en: () => Promise.resolve({ default: { 'settings.orders': 'Orders' } }),
  nl: () =>
    Promise.resolve({
      default: { 'settings.orders': 'Bestellingen', 'settings.orders.help': 'Plaatsen' },
    }),
});

async function renderAt(
  path: string,
  permissions: string[],
  { status = 200, language = 'en' } = {},
) {
  const fetch = vi.fn(() => Promise.resolve(Response.json({ seats: 8, status }, { status })));
  const Layout = ({ children }: { children: React.ReactNode }) => (
    <>
      <p data-testid="navigation">{useNavigation(features).map(({ to }) => `${to} `)}</p>
      {children}
    </>
  );
  const i18n = await createI18n({ language, baseLanguage: 'en', namespaces: [ordersMessages] });
  const app = testApp({ features, fetch, path, i18n, layout: Layout, user: { permissions } });
  render(app.element);
  return { ...app, fetch };
}

const everything = ['orders.settings.manage-tenant', 'mail.settings.manage-tenant'];

describe('A settings place', () => {
  it('lists the sections in the order of the app and opens one at its own address', async () => {
    await renderAt('/settings/orders', everything);

    await waitFor(() => {
      expect(screen.getByTestId('orders-section')).toHaveTextContent('8');
    });
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Settings');
    const [first, second] = screen.getAllByTestId(/^settings-(orders|mail)$/);
    expect(first).toHaveTextContent('Orders Seats per order');
    expect(first).toHaveAttribute('aria-current', 'page');
    expect(second).toHaveAttribute('href', '/settings/mail');
  });

  it('starts with the list, and has a way back to it from a section', async () => {
    const { router } = await renderAt('/settings', everything);
    expect(await screen.findByTestId('settings-orders')).toBeInTheDocument();
    expect(screen.queryByTestId('settings-back')).not.toBeInTheDocument();

    await router.navigate({ to: '/settings/mail' });

    expect(await screen.findByTestId('mail-section')).toBeInTheDocument();
    expect(screen.getByTestId('settings-back')).toHaveAttribute('href', '/settings');
  });

  it('shows an admin only the sections they have the right for', async () => {
    await renderAt('/settings', ['mail.settings.manage-tenant']);

    expect(await screen.findByTestId('settings-mail')).toBeInTheDocument();
    expect(screen.queryByTestId('settings-orders')).not.toBeInTheDocument();
  });

  it('refuses a direct link to another section, without asking the API', async () => {
    const { fetch } = await renderAt('/settings/orders', ['mail.settings.manage-tenant']);

    expect(await screen.findByTestId('settings-refused')).toHaveTextContent(
      'You do not have access to this.',
    );
    expect(screen.queryByTestId('orders-section')).not.toBeInTheDocument();
    expect(fetch).not.toHaveBeenCalled();
  });

  it('does not know a section the app left out', async () => {
    await renderAt('/platform-settings/orders', everything);

    expect(await screen.findByTestId('page-not-found')).toBeInTheDocument();
  });

  it('is in the navigation of whoever may open a section', async () => {
    await renderAt('/settings', ['orders.settings.manage-tenant']);

    expect(await screen.findByTestId('navigation')).toHaveTextContent(/^\/settings$/);
  });

  it('keeps the list on the screen when a section fails to load', async () => {
    await renderAt('/settings/orders', everything, { status: 500 });

    expect(await screen.findByTestId('problem')).toBeInTheDocument();
    expect(screen.getByTestId('settings-mail')).toBeInTheDocument();
  });

  it('has the same look for the platform, in the language of the app', async () => {
    await renderAt('/platform-settings', everything, { language: 'nl' });

    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent(
      'Platforminstellingen',
    );
    expect(screen.getByRole('navigation')).toHaveAccessibleName('Platforminstellingen');
  });

  it('names a section in the language of its module', async () => {
    await renderAt('/settings', everything, { language: 'nl' });

    expect(await screen.findByTestId('settings-orders')).toHaveTextContent('Bestellingen Plaatsen');
  });
});

describe('A field of a setting', () => {
  function Origin({ origin }: { origin: SettingOrigin }) {
    const field = useSettingField()(origin, 'Per order.');
    const choice = useSettingChoice()(origin);
    return <p data-testid="origin">{JSON.stringify([field, choice])}</p>;
  }

  async function describeOrigin(origin: SettingOrigin) {
    const section: SettingsSection = {
      ...mail,
      component: lazyPage(
        () => Promise.resolve({ Section: () => <Origin origin={origin} /> }),
        'Section',
      ),
    };
    const { element } = testApp({
      features: [tenantSettings([section])],
      fetch: () => Promise.reject(new Error('no call expected')),
      path: '/settings/mail',
      user: { permissions: everything },
    });
    render(element);
    return JSON.parse((await screen.findByTestId('origin')).textContent) as unknown;
  }

  it('says who set the value, after its own help', async () => {
    expect(await describeOrigin({ setIn: 'Tenant', lockedBy: null })).toEqual([
      { description: 'Per order. Set by your organisation.', isReadOnly: false },
      { description: 'Set by your organisation.', isDisabled: false },
    ]);
  });

  it('cannot be changed when locked, and says why', async () => {
    const reason =
      'Set by the platform. The platform locked this setting: it is the same for every organisation.';
    expect(await describeOrigin({ setIn: 'Platform', lockedBy: 'Platform' })).toEqual([
      { description: `Per order. ${reason}`, isReadOnly: true },
      { description: reason, isDisabled: true },
    ]);
  });
});

describe('A secret setting', () => {
  function SecretForm({ isSet, isReadOnly }: { isSet: boolean; isReadOnly: boolean }) {
    const [value, setValue] = useState<string | null>('');
    return (
      <>
        <SecretSettingField
          name="apiKey"
          label="API key"
          testId="api-key"
          isSet={isSet}
          isReadOnly={isReadOnly}
          value={value}
          onChange={setValue}
        />
        <p data-testid="value">{JSON.stringify(value)}</p>
      </>
    );
  }

  async function renderSecret({ isSet = true, isReadOnly = false } = {}) {
    const Section = () => <SecretForm isSet={isSet} isReadOnly={isReadOnly} />;
    const section = { ...mail, component: lazyPage(() => Promise.resolve({ Section }), 'Section') };
    const { element } = testApp({
      features: [tenantSettings([section])],
      fetch: () => Promise.reject(new Error('no call expected')),
      path: '/settings/mail',
      user: { permissions: everything },
    });
    render(element);
    return screen.findByTestId('api-key');
  }

  const value = () => screen.getByTestId('value');

  it('says that a value is set but never shows it, and the browser does not fill it in', async () => {
    const field = await renderSecret();

    expect(field).toHaveValue('');
    expect(field).toHaveAttribute('type', 'password');
    expect(field).toHaveAttribute('autocomplete', 'new-password');
    expect(field).toHaveAccessibleDescription(
      'A value is set and never shown. Type a new one to replace it.',
    );
    expect(value()).toHaveTextContent('""');
  });

  it('replaces the value with what the admin types', async () => {
    await userEvent.type(await renderSecret(), 'new');

    expect(value()).toHaveTextContent('"new"');
  });

  it('removes the value on save, and can still keep it', async () => {
    const field = await renderSecret();

    await userEvent.click(screen.getByTestId('api-key-remove'));
    expect(value()).toHaveTextContent('null');
    expect(field).toHaveAccessibleDescription('The value is removed when you save.');

    await userEvent.click(screen.getByTestId('api-key-remove'));
    expect(value()).toHaveTextContent('""');
  });

  it.each([{ isSet: false }, { isReadOnly: true }])('has nothing to remove: %o', async (state) => {
    await renderSecret(state);

    await waitFor(() => {
      expect(screen.queryByTestId('api-key-remove')).not.toBeInTheDocument();
    });
  });
});
