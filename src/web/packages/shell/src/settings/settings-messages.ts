/** The texts of the settings places and of `SettingsForm`. */
export interface SettingsMessages {
  title: string;
  platformTitle: string;
  /** Beside the list, no section open. */
  choose: string;
  setInApp: string;
  setInPlatform: string;
  setInTenant: string;
  lockedByPlatform: string;
  lockedByTenant: string;
  /** The buttons of `SettingsForm`. */
  save: string;
  useDefault: string;
  /** A secret field: the value itself is never shown. */
  secretSet: string;
  secretNotSet: string;
  secretRemoved: string;
  removeSecret: string;
  keepSecret: string;
}
