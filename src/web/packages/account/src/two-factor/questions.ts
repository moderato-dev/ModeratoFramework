/** What the server sends with the step `two-factor`. */
export interface SecondStepQuestion {
  hasAuthenticator: boolean;
  hasPasskey: boolean;
  /** The ways back the app chose, and this user can use. */
  hasRecoveryCodes: boolean;
  hasMailReset: boolean;
  hasPhoneReset: boolean;
  /** `mail` or `phone`: a reset code is on its way. */
  codeSentBy?: string | null;
}

/** What the server sends with the step `set-up-two-factor`. */
export interface SetUpQuestion {
  canAddPasskey: boolean;
  /** The key for the authenticator app, once the user asked for it. */
  key?: string | null;
  uri?: string | null;
  isSetUp: boolean;
  /** Shown this once. */
  recoveryCodes?: string[] | null;
}
