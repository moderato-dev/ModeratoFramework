import { useApiMutation } from '@moderato-dev/api';
import type * as Model from '@ticketing/api/reservations';
import {
  changePlatformOrderSettingsMutation,
  reservationsQueries,
} from '@ticketing/api/reservations';

type Change = Model.ChangePlatformOrderSettingsRequest;

/** Saves the settings; `toCorrect` is the change that waits for a choice, because a tenant is above its limit. */
export function usePlatformOrderSettings() {
  const save = useApiMutation(changePlatformOrderSettingsMutation(), {
    invalidates: [reservationsQueries.all()],
  });
  const isToCorrect = save.error?.messageKey === 'settings.correction-required';
  return {
    mutate: save.mutate,
    correct: (correction: Change['correction'], onSuccess: () => void) => {
      if (save.variables) {
        save.mutate({ ...save.variables, correction }, { onSuccess });
      }
    },
    isPending: save.isPending,
    error: isToCorrect ? null : save.error,
    toCorrect: isToCorrect ? save.variables : undefined,
    cancel: save.reset,
  };
}
