import { useApiMutation } from '@moderato-dev/api';
import {
  identityQueries,
  sendInvitationAgain,
  withdrawInvitation,
} from '../../api/generated/identity/index.js';

export type InvitationChange = 'sendAgain' | 'withdraw';

const changes = { sendAgain: sendInvitationAgain, withdraw: withdrawInvitation };

export const useChangeInvitation = () =>
  useApiMutation(
    ({ kind, invitationId }: { kind: InvitationChange; invitationId: string }, init) =>
      changes[kind](invitationId, init),
    { invalidates: [identityQueries.all()] },
  );
