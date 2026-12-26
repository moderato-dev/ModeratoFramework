import { expect, test } from '@playwright/test';
import { grace } from '../shared/personas.js';
import { signIn } from '../shared/sign-in.js';
import { InvitationsPage } from './pages/InvitationsPage.js';

test.describe('Inviting a colleague', { tag: '@backoffice' }, () => {
  test('a click on a role counts when leaving the address shows a message', async ({ page }) => {
    await signIn(page, grace, '/admin/users/invitations');
    const invitations = new InvitationsPage(page);
    await invitations.invite.click();
    await invitations.email.fill('bad');

    // Pressed as long as a person does: the message must not move the role away before the release.
    await invitations.roleLabel('viewer').click({ delay: 200 });

    await expect(invitations.email).toHaveAttribute('aria-invalid', 'true');
    await expect(invitations.role('viewer')).toBeChecked();
  });
});
