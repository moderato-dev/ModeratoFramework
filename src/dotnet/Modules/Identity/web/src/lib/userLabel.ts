interface Nameable {
  displayName?: string | null;
  email?: string | null;
  userName?: string | null;
}

/** The name of a user wherever it is shown: the display name, else the e-mail address, else the user name. */
export function userLabel(user: Nameable): string {
  return [user.displayName, user.email, user.userName].find((name) => name?.trim()) ?? '';
}
