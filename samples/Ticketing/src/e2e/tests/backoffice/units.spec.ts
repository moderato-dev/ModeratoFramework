import { expect, test, type Page } from '@playwright/test';
import { grace, vera } from '../shared/personas.js';
import { newPerson, signIn } from '../shared/sign-in.js';
import { UnitAdminPage } from './pages/UnitAdminPage.js';

const csrf = { 'X-CSRF': '1' };

// What an organisation admin does in the admin area: give a user a role on one venue.
async function giveRoleOnVenue(admin: Page, user: string, role: string, venueSlug: string) {
  const venues = await admin.request.get(`/api/moderato/units/options?unitType=venue&search=City`, {
    headers: csrf,
  });
  const venueId = ((await venues.json()) as { items: { id: string; slug: string }[] }).items.find(
    (venue) => venue.slug === venueSlug,
  )?.id;
  const users = await admin.request.fetch('/api/moderato/identity/users', {
    method: 'QUERY',
    headers: csrf,
    data: { search: user },
  });
  const userId = ((await users.json()) as { items: { appUserId: string }[] }).items[0]?.appUserId;
  const assigned = await admin.request.put(
    `/api/moderato/identity/users/${userId}/roles/${role}?unitId=${venueId}`,
    { headers: csrf },
  );
  expect(assigned.ok()).toBe(true);
}

test.describe('The admin area of a venue', { tag: '@backoffice' }, () => {
  test('an organisation admin finds members, roles and the settings of a venue', async ({
    page,
  }) => {
    await signIn(page, grace, '/v/city-theatre/admin');
    const admin = new UnitAdminPage(page);

    await expect(admin.users).toBeVisible();
    await expect(admin.roles).toBeVisible();
    await expect(admin.venue).toBeVisible();
  });

  test('a venue admin sees and changes only the venue they have the right for', async ({
    browser,
  }) => {
    const organisation = await newPerson(browser);
    const person = await newPerson(browser);
    // The user exists after the first sign-in; then the organisation admin gives the role on one venue.
    await signIn(person.page, vera, '/catalog');
    await signIn(organisation.page, grace, '/admin');
    await giveRoleOnVenue(organisation.page, 'vera', 'venue-admin', 'city-theatre');

    // A role change ends the sessions of the user: the new right needs a new sign-in.
    await signIn(person.page, vera, '/v/city-theatre/admin');
    const own = new UnitAdminPage(person.page);
    await expect(own.users).toBeVisible();
    await expect(own.roles).toBeVisible();
    await expect(own.venue).toBeVisible();
    await own.venueOpen.click();
    await expect(own.venueName).toHaveValue(/Theatre/);
    const name = `City Theatre ${Date.now()}`;
    await own.venueName.fill(name);
    // Save is disabled while it saves too: only the response tells that a reload cannot abort it.
    const saved = person.page.waitForResponse(
      (response) =>
        response.request().method() === 'PUT' && response.url().includes('/api/catalog/venues/'),
    );
    await own.venueSave.click();
    expect((await saved).status()).toBe(204);
    await person.page.reload();
    await expect(own.venueName).toHaveValue(name);

    await person.page.goto('/v/riverside-hall/admin');
    const other = new UnitAdminPage(person.page);
    await expect(other.empty).toBeVisible();
    await expect(other.admin).toBeHidden();
    await person.page.goto('/v/riverside-hall/venue');
    await expect(other.venueRefused).toBeVisible();
    await expect(other.venueName).toBeHidden();

    await organisation.context.close();
    await person.context.close();
  });
});
