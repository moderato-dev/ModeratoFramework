import { ApiProblem } from '@moderato-dev/api';
import { describe, expect, it, vi } from 'vitest';
import {
  createTelemetrySink,
  errorLogger,
  newTraceparent,
  problemLogger,
  withTraceparent,
  type TelemetryEvent,
} from '../src/telemetry.js';

describe('Telemetry', () => {
  it('logs 4xx and 5xx problems with their trace id', () => {
    const events: TelemetryEvent[] = [];
    const log = problemLogger((e) => events.push(e));
    log(
      ApiProblem.from(409, {
        type: 'https://errors/conflict',
        title: 'Conflict',
        status: 409,
        code: 'Account.Closed',
        traceId: 't-1',
      }),
    );
    log(ApiProblem.from(500, { status: 500, title: 'Server error', traceId: 't-2' }));
    expect(events).toEqual([
      expect.objectContaining({
        kind: 'problem',
        status: 409,
        code: 'Account.Closed',
        traceId: 't-1',
      }),
      expect.objectContaining({ kind: 'problem', status: 500, traceId: 't-2' }),
    ]);
  });

  it('does not log an ended session or a network failure', () => {
    const sink = vi.fn();
    const log = problemLogger(sink);
    log(ApiProblem.from(401, {}));
    log(ApiProblem.network(new TypeError('offline')));
    expect(sink).not.toHaveBeenCalled();
  });

  it('logs unexpected errors but leaves API problems to the problem logger', () => {
    const sink = vi.fn();
    const log = errorLogger(sink);
    log(new Error('boom'));
    log(ApiProblem.from(404, {}));
    expect(sink).toHaveBeenCalledOnce();
    expect(sink).toHaveBeenCalledWith(expect.objectContaining({ kind: 'error', message: 'boom' }));
  });

  it('beacons to the telemetry endpoint when one is configured', () => {
    const sendBeacon = vi.fn(() => true);
    vi.stubGlobal('navigator', { sendBeacon });
    createTelemetrySink('/telemetry')({ kind: 'error', message: 'x', page: '/' });
    expect(sendBeacon).toHaveBeenCalledWith('/telemetry', expect.any(Blob));
    vi.unstubAllGlobals();
  });

  it('creates W3C trace parents', () => {
    expect(newTraceparent()).toMatch(/^00-[0-9a-f]{32}-[0-9a-f]{16}-01$/);
  });

  it('adds a trace parent to requests without one', async () => {
    const fetch = vi.fn<(request: Request) => Promise<Response>>(() =>
      Promise.resolve(new Response()),
    );
    await withTraceparent(fetch as unknown as typeof globalThis.fetch)(
      'https://api.example/accounts',
    );
    expect(fetch.mock.calls[0]![0].headers.get('traceparent')).toMatch(/^00-/);
  });
});
