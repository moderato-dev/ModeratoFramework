import { useApiMutation } from '@moderato-dev/api';
import type * as Model from '@ticketing/api/reservations';
import {
  changePlatformOrderSettingsMutation,
  reservationsQueries,
} from '@ticketing/api/reservations';

type Change = Model.ChangePlatformOrderSettingsRequest;

/** Saves the settings; `toCorrect` is the change that waits for a choice, because a tenant is above its limit. */
export function usePlatformOrderSettings(onSaved: () => void) {
  const save = useApiMutation(changePlatformOrderSettingsMutation(), {
    invalidates: [reservationsQueries.all()],
  });
  const isToCorrect = save.error?.messageKey === 'settings.correction-required';
  return {
    change: (request: Change) => {
      save.mutate(request, { onSuccess: onSaved });
    },
    isPending: save.isPending,
    error: isToCorrect ? null : save.error,
    toCorrect: isToCorrect ? save.variables : undefined,
    cancel: save.reset,
  };
}
