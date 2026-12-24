import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { auditTexts } from '../i18n.js';
import { canReadAudit } from './auditRights.js';
import { traceUrlOf } from './traceUrlOf.js';

describe('The rights on the audit log', () => {
  it.each(['orders.audit.read-views', 'orders.audit.read-changes', 'identity.audit.read-security'])(
    'one is enough: %s',
    (permission) => {
      expect(canReadAudit(new Set(['payments.payments.read', permission]))).toBe(true);
    },
  );

  it('do not include other permissions, nor the security events of every tenant', () => {
    const granted = new Set(['payments.payments.read', 'identity.audit.read-platform-security']);
    expect(canReadAudit(granted)).toBe(false);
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

describe('The texts of the audit keys of the app', () => {
  it('come from every module, one set per language, without its other texts', async () => {
    const { languages } = auditTexts({
      './Orders/en.json': () => Promise.resolve({ 'audit.orders.placed': 'Placed', closed: 'x' }),
      './Orders/nl.json': () => Promise.resolve({ 'audit.orders.placed': 'Geplaatst' }),
      './Halls/en.json': () => Promise.resolve({ 'audit.halls.created': 'Created' }),
    });

    expect(await languages['en']?.()).toEqual({
      'audit.orders.placed': 'Placed',
      'audit.halls.created': 'Created',
    });
    expect(await languages['nl']?.()).toEqual({ 'audit.orders.placed': 'Geplaatst' });
  });
});
