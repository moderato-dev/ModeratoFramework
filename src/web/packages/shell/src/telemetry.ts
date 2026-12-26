import { isApiProblem, type ApiProblem, type ApiTransport } from '@moderato-dev/api';
import type { Metric } from 'web-vitals';

const httpUnauthorized = 401;
const hexRadix = 16;
const traceIdBytes = 16;
const spanIdBytes = 8;

export type TelemetryEvent =
  | {
      kind: 'web-vital';
      name: Metric['name'];
      value: number;
      rating: Metric['rating'];
      id: string;
      page: string;
    }
  | {
      kind: 'problem';
      status: number;
      type: string | undefined;
      code: string | undefined;
      traceId: string | undefined;
      page: string;
    }
  | {
      /** The server rejected fields the form's schema let through: client and server validation disagree. Names only, never values. */
      kind: 'validation-mismatch';
      fields: string[];
      traceId: string | undefined;
      page: string;
    }
  | { kind: 'error'; message: string; page: string };

/** Where telemetry goes; the default sink beacons to `telemetryEndpoint` or logs to the console. */
export type TelemetrySink = (event: TelemetryEvent) => void;

const page = () => (typeof location === 'undefined' ? '' : location.pathname);

export function createTelemetrySink(endpoint: string | undefined): TelemetrySink {
  return (event) => {
    if (
      endpoint &&
      typeof navigator !== 'undefined' &&
      typeof navigator.sendBeacon === 'function'
    ) {
      navigator.sendBeacon(
        endpoint,
        new Blob([JSON.stringify(event)], { type: 'application/json' }),
      );
      return;
    }
    const log = event.kind === 'web-vital' ? console.debug : console.warn;
    log('[moderato]', event);
  };
}

/**
 * Logs API problems the user can act on (4xx, without a session-ended 401) and every 5xx, with the
 * backend's `traceId` so a support request finds the server trace. `sessionEnds: false` (an app without sign-in): a 401
 * is no ended session, so it is logged too.
 */
export function problemLogger(
  sink: TelemetrySink,
  { sessionEnds = true } = {},
): (problem: ApiProblem) => void {
  return (problem) => {
    if (problem.kind === 'network' || (sessionEnds && problem.status === httpUnauthorized)) {
      return;
    }
    sink({
      kind: 'problem',
      status: problem.status,
      type: problem.type,
      code: problem.code,
      traceId: problem.traceId,
      page: page(),
    });
  };
}

/**
 * Reports a failed save whose validation problem the form's schema did not catch (a client/server mismatch), with the
 * problem's field names and `traceId`, never the values. The shell calls it for every failed mutation.
 */
export function validationMismatchLogger(sink: TelemetrySink): (error: unknown) => void {
  return (error) => {
    if (!isApiProblem(error) || error.kind !== 'validation') {
      return;
    }
    sink({
      kind: 'validation-mismatch',
      fields: Object.keys(error.fieldErrors),
      traceId: error.traceId,
      page: page(),
    });
  };
}

/** Reports an unexpected error caught by an error boundary (API problems are logged where they occur). */
export function errorLogger(sink: TelemetrySink): (error: unknown) => void {
  return (error) => {
    if (isApiProblem(error)) {
      return;
    }
    sink({
      kind: 'error',
      message: error instanceof Error ? error.message : String(error),
      page: page(),
    });
  };
}

/** Core Web Vitals (LCP, INP, CLS, FCP, TTFB) to the sink, each once its value is final. */
export function reportWebVitals(sink: TelemetrySink): void {
  const send = (metric: Metric) => {
    sink({
      kind: 'web-vital',
      name: metric.name,
      value: metric.value,
      rating: metric.rating,
      id: metric.id,
      page: page(),
    });
  };
  // Its own file, after the first load; the browser keeps the earlier measurements. Without the file: no measurements.
  import('web-vitals').then(
    ({ onCLS, onFCP, onINP, onLCP, onTTFB }) => {
      onLCP(send);
      onINP(send);
      onCLS(send);
      onFCP(send);
      onTTFB(send);
    },
    () => undefined,
  );
}

const hex = (bytes: number) => {
  const values = crypto.getRandomValues(new Uint8Array(bytes));
  return Array.from(values, (b) => b.toString(hexRadix).padStart(2, '0')).join('');
};

/** A W3C `traceparent` for one browser → backend call, so the server trace starts in the browser. */
export const newTraceparent = (): string => `00-${hex(traceIdBytes)}-${hex(spanIdBytes)}-01`;

/** Wraps fetch to send a `traceparent` with every request that does not carry one. */
export function withTraceparent(fetch: ApiTransport): ApiTransport {
  return (request, upload) => {
    if (!request.headers.has('traceparent')) {
      request.headers.set('traceparent', newTraceparent());
    }
    return fetch(request, upload);
  };
}
