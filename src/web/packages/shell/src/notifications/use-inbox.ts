import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { deviceId } from './device.js';
import { defaultInboxPath, inboxApi } from './inbox-api.js';

const pageSize = 20;
// Until the first answer says how often the client app wants the bell to ask.
const firstIntervalSeconds = 60;

/** The bell: the unread count, asked again at the interval the client app set on the server. */
export function useInboxState(path = defaultInboxPath) {
  const api = useMemo(() => inboxApi(path), [path]);
  return useQuery({
    queryKey: ['moderato', 'inbox', path, 'state'],
    queryFn: api.state,
    refetchInterval: (query) =>
      (query.state.data?.pollIntervalSeconds ?? firstIntervalSeconds) * 1000,
  });
}

/** The list (inbox or archive) with `showMore`, and the actions on it. Every action has its `mutation` for its error. */
export function useInbox(isArchived: boolean, path = defaultInboxPath) {
  const api = useMemo(() => inboxApi(path), [path]);
  const queryClient = useQueryClient();
  const [take, setTake] = useState(pageSize);
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['moderato', 'inbox', path] });
  const list = useQuery({
    queryKey: ['moderato', 'inbox', path, 'list', isArchived, take],
    queryFn: () => api.list(isArchived, take),
    refetchInterval: false,
  });
  const markRead = useMutation({
    mutationFn: (id: string) => api.markRead(id, deviceId()),
    onSuccess: refresh,
  });
  const markAllRead = useMutation({
    mutationFn: () => api.markAllRead(deviceId()),
    onSuccess: refresh,
  });
  const archive = useMutation({ mutationFn: api.archive, onSuccess: refresh });
  return {
    list,
    markRead,
    markAllRead,
    archive,
    showMore: () => {
      setTake((current) => current + pageSize);
    },
  };
}
