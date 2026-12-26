import { useApiMutation } from '@moderato-dev/api';
import { useState } from 'react';
import {
  addOwnPasskeyMutation,
  identityQueries,
  startOwnPasskeyMutation,
} from '../../api/generated/identity/index.js';
import { createPasskey } from './createPasskey.js';

/** The password, the browser that makes the passkey, and the server that keeps it. */
export function useAddPasskey(onDone: () => void) {
  const [isStopped, setIsStopped] = useState(false);
  const [isAsking, setIsAsking] = useState(false);
  const start = useApiMutation(startOwnPasskeyMutation());
  const add = useApiMutation(addOwnPasskeyMutation(), { invalidates: [identityQueries.all()] });

  const makePasskey = async (options: string, setUpToken: string, name: string) => {
    setIsAsking(true);
    const credential = await createPasskey(options);
    setIsAsking(false);
    setIsStopped(credential === undefined);
    if (credential !== undefined) {
      add.mutate(
        { setUpToken, credential, name: name.trim() || null },
        {
          onSuccess: ({ recoveryCodes }) => {
            if (recoveryCodes.length === 0) {
              onDone();
            }
          },
        },
      );
    }
  };

  return {
    recoveryCodes: add.data?.recoveryCodes,
    error: start.error ?? add.error,
    isPending: start.isPending || isAsking || add.isPending,
    /** The browser made no passkey. */
    isStopped,
    add: (currentPassword: string, name: string) => {
      setIsStopped(false);
      start.mutate(
        { currentPassword },
        {
          onSuccess: ({ options, setUpToken }) => {
            void makePasskey(options, setUpToken, name);
          },
        },
      );
    },
  };
}
