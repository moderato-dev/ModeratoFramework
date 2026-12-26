/** The question of the step `link-login`: whose account is this address? */
export interface LinkLoginQuestion {
  email: string;
  isCodeNeeded: boolean;
  /** Null: that proof is not asked. */
  oldSignInUrl: string | null;
  /** The person signed in with an account of somebody else. */
  isOtherAccount: boolean;
}
