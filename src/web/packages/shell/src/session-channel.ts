/** The channel the tabs of an app share about the session; `/bff/signed-in` posts `signed-in` on it (ADR-0047). */
export const sessionChannelName = 'moderato-session';

/** `signed-out/t/acme`: of that tenant only. */
export type SessionMessage = 'signed-in' | `signed-out${string}`;

/** The part of `BroadcastChannel` the watch uses (tests pass a fake). */
export interface SessionChannel {
  postMessage(message: SessionMessage): void;
  addEventListener(type: 'message', listener: (event: MessageEvent<unknown>) => void): void;
  close(): void;
}

export const defaultChannel = (): SessionChannel | undefined =>
  typeof BroadcastChannel === 'undefined' ? undefined : new BroadcastChannel(sessionChannelName);
