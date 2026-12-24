import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { auditedModulesOf, canReadAudit } from './auditRights.js';
import { traceUrlOf } from './traceUrlOf.js';

describe('The rights on the audit log', () => {
  it('come from the permissions of each module', () => {
    const granted = new Set([
      'orders.audit.read-views',
      'orders.audit.read-changes',
      'identity.audit.read-security',
      'payments.payments.read',
    ]);
    expect(auditedModulesOf(granted)).toEqual(['identity', 'orders']);
    expect(canReadAudit(granted)).toBe(true);
    expect(canReadAudit(new Set(['payments.payments.read']))).toBe(false);
  });
});

describe('The link to a trace', () => {
  it('fills in the trace ID', () => {
    expect(traceUrlOf('https://monitor.example/traces/{traceId}', 'abc')).toBe(
      'https://monitor.example/traces/abc',
    );
  });

  it('is left out without a trace, without an address or with one that is no web address', () => {
    expect(traceUrlOf('https://monitor.example/{traceId}', null)).toBeUndefined();
    expect(traceUrlOf(undefined, 'abc')).toBeUndefined();
    expect(traceUrlOf('javascript:alert(1)//{traceId}', 'abc')).toBeUndefined();
  });
});

describe('The texts of the security events', () => {
  it.each(['en', 'nl', 'fr', 'de'])('are those of the identity module (%s)', (language) => {
    const read = (path: string) =>
      JSON.parse(readFileSync(new URL(path, import.meta.url), 'utf8')) as Record<string, unknown>;
    const own = read(`../locales/${language}.json`);
    const identity = read(
      `../../../../Identity/Moderato.Modules.Identity/locales/${language}.json`,
    );
    const keys = Object.keys(identity).filter((key) => key.startsWith('audit.'));
    expect(keys.map((key) => own[key])).toEqual(keys.map((key) => identity[key]));
  });
});
