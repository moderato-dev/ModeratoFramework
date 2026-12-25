/** What the server sends with the step `consent`. */
export interface ConsentQuestion {
  application: {
    name: string;
    /** Host of the document the application publishes about itself. */
    publishedBy: string | null;
    /** Where the browser goes with the answer. */
    redirectHost: string | null;
    /** False: nobody checked that the name is true. */
    isVerified: boolean;
  };
  userName: string;
  /** Name of the tenant; null in an app without tenants. */
  tenant: string | null;
  canChooseTenant: boolean;
  groups: PermissionGroup[];
}

export interface PermissionGroup {
  name: string;
  title: string;
  description: string | null;
  /** As the user chose the last time; a group that was not asked before starts selected. */
  isSelected: boolean;
  /** The application did not ask for it the last time. */
  isNew: boolean;
}

/** What the server sends with the step `choose-tenant`: the tenants this browser is signed in to. */
export interface TenantQuestion {
  tenants: { id: string; name: string }[];
}
