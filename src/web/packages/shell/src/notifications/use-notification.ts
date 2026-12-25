import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useMemo } from 'react';
import { deviceId } from './device.js';
import { defaultInboxPath, inboxApi } from './inbox-api.js';

/** One notification for its detail screen; an unread one is marked read on this device once it is shown. */
export function useNotification(id: string, path = defaultInboxPath) {
  const api = useMemo(() => inboxApi(path), [path]);
  const queryClient = useQueryClient();
  const item = useQuery({
    queryKey: ['moderato', 'inbox', path, 'item', id],
    queryFn: () => api.get(id),
    throwOnError: false,
    retry: false,
  });
  const markRead = useMutation({
    mutationFn: () => api.markRead(id, deviceId()),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['moderato', 'inbox', path] }),
  });
  const { mutate } = markRead;
  const isUnread = item.data?.isRead === false;
  useEffect(() => {
    if (isUnread) {
      mutate();
    }
  }, [isUnread, mutate]);
  return { item, markRead };
}
