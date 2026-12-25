import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo, useRef } from 'react';
import { deviceId } from './device.js';
import { defaultInboxPath, inboxApi } from './inbox-api.js';

const msPerSecond = 1000;

const pageSize = 20;
// Until the first answer says how often the client app wants the bell to ask.
const firstIntervalSeconds = 60;

/** The bell: the unread count, asked again at the interval the client app set on the server. */
export function useInboxState(path = defaultInboxPath) {
  const api = useMemo(() => inboxApi(path), [path]);
  return useQuery({
    queryKey: ['moderato', 'inbox', path, 'state'],
    queryFn: api.state,
    throwOnError: false,
    refetchInterval: (query) =>
      (query.state.data?.pollIntervalSeconds ?? firstIntervalSeconds) * msPerSecond,
  });
}

/** The list (inbox or archive) with `showMore`, and the actions on it. Every action has its `mutation` for its error. */
export function useInbox(isArchived: boolean, path = defaultInboxPath) {
  const api = useMemo(() => inboxApi(path), [path]);
  const queryClient = useQueryClient();
  const refresh = () => queryClient.invalidateQueries({ queryKey: ['moderato', 'inbox', path] });
  const list = useInfiniteQuery({
    queryKey: ['moderato', 'inbox', path, 'list', isArchived],
    queryFn: ({ pageParam }) => api.list(isArchived, pageParam, pageSize),
    initialPageParam: 0,
    getNextPageParam: (last, pages) =>
      last.hasMore ? pages.reduce((count, page) => count + page.items.length, 0) : undefined,
    throwOnError: false,
  });
  // The popover keeps the list mounted: when the polled count changes, ask for the list again.
  const unread = useInboxState(path).data?.unreadCount;
  const seen = useRef(unread);
  useEffect(() => {
    if (seen.current !== unread) {
      seen.current = unread;
      void queryClient.invalidateQueries({ queryKey: ['moderato', 'inbox', path, 'list'] });
    }
  }, [unread, path, queryClient]);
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
    items: list.data?.pages.flatMap((page) => page.items),
    hasMore: list.hasNextPage,
    markRead,
    markAllRead,
    archive,
    showMore: () => {
      void list.fetchNextPage();
    },
  };
}
