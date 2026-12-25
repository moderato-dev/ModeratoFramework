/** The tabs of the page of one user, as they are in its URL. */
export const userTabs = ['profile', 'sign-in-methods', 'roles', 'sessions', 'history'] as const;
export type UserTab = (typeof userTabs)[number];
