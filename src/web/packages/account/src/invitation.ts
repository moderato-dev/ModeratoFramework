import type { SignInFlow } from './flow.js';
import type { PasswordRules } from './passwordRules.js';
import { request, type Answer } from './request.js';

/** What the link of an invitation is for, and how the person goes on. */
export interface OpenedInvitation {
  email: string;
  /** null when the app has no tenants. */
  tenantName: string | null;
  /** Where the sign-in that accepts starts; null: the person chooses a password here. */
  signInPath: string | null;
  passwordRules: PasswordRules | null;
}

/** The invitation API of `Moderato.Modules.Identity.AccountMail`. */
export interface InvitationLink {
  open: () => Promise<Answer<OpenedInvitation>>;
  /** Makes the account and signs in with it; the answer is where to go. */
  accept: (email: string, displayName: string, newPassword: string) => Promise<Answer<string>>;
}

export const invalidInvitation = 'identity.invitation-invalid';

/** `base`: the tenant's path or `''`; `hash`: the token, which no server gets in a URL. */
export function createInvitation(base: string, hash: string, flow: SignInFlow): InvitationLink {
  const url = `${base}/api/moderato/identity/account/invitation`;
  const token = hash.replace(/^#/, '');
  const signInPage = `${base}/account`;
  return {
    open: () =>
      token ? request(url, { token }) : Promise.resolve({ problem: { code: invalidInvitation } }),
    accept: async (email, displayName, newPassword) => {
      const accepted = await request<undefined>(`${url}/accept`, {
        token,
        displayName,
        newPassword,
      });
      if ('problem' in accepted) {
        return accepted;
      }
      // The account is there: whatever goes wrong now, the sign-in page helps on.
      await flow.identify(email);
      const signedIn = await flow.checkPassword(newPassword);
      return { value: ('state' in signedIn && signedIn.state.url) || signInPage };
    },
  };
}
