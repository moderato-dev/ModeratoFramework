import type { UserAccessResponse, UserResponse } from '../../api/generated/identity/index.js';
import type { UserTab } from '../../lib/userTabs.js';
import { ProfilePanel } from './ProfilePanel.js';
import { RolesPanel } from './RolesPanel.js';
import { SessionsPanel } from './SessionsPanel.js';
import { SignInHistoryPanel } from './SignInHistoryPanel.js';
import { SignInMethodsPanel } from './SignInMethodsPanel.js';

interface UserTabPanelProps {
  tab: UserTab;
  user: UserResponse;
  access: UserAccessResponse;
}

export function UserTabPanel({ tab, user, access }: UserTabPanelProps) {
  switch (tab) {
    case 'profile':
      return <ProfilePanel user={user} canEdit={access.canEdit} />;
    case 'sign-in-methods':
      return <SignInMethodsPanel user={user} canSetPassword={access.canSetOneTimePassword} />;
    case 'roles':
      return <RolesPanel userId={user.appUserId} />;
    case 'sessions':
      return <SessionsPanel userId={user.appUserId} canEnd={access.canEndSessions} />;
    case 'history':
      return <SignInHistoryPanel userId={user.appUserId} />;
  }
}
