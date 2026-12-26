import { globSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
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

const dotnet = join(import.meta.dirname, '../../../../..');
const languages = ['en', 'nl', 'fr', 'de'];
const textsOf = (project: string, language: string) =>
  JSON.parse(readFileSync(join(dotnet, project, 'locales', `${language}.json`), 'utf8')) as Record<
    string,
    unknown
  >;

describe('The texts of the events of the framework', () => {
  it.each(
    [
      'Modules/Identity/Moderato.Modules.Identity',
      'AspNetCore/Moderato.AspNetCore.Mcp',
      'Modules/Files/Moderato.Files.EntityFrameworkCore',
    ].flatMap((project) => languages.map((language) => [project, language] as const)),
  )('are those of %s (%s)', (project, language) => {
    const own = textsOf('Modules/Audit/web/src', language);
    const theirs = textsOf(project, language);
    const keys = Object.keys(theirs).filter((key) => key.startsWith('audit.'));
    expect(keys.map((key) => own[key])).toEqual(keys.map((key) => theirs[key]));
  });

  it.each(languages)('cover every key its packages record (%s)', (language) => {
    const own = textsOf('Modules/Audit/web/src', language);
    const keys = globSync('**/*.cs', {
      cwd: dotnet,
      exclude: (path) => /(^|\/)(web|bin|obj|[^/]*Tests)$/.test(path),
    }).flatMap((file) =>
      [
        ...readFileSync(join(dotnet, file), 'utf8').matchAll(
          /"(audit\.(?:files|identity|mcp|security|tenants)\.[a-z-]+)"/g,
        ),
      ].map(([, key]) => key ?? ''),
    );
    expect(keys).toContain('audit.identity.role-assigned');
    expect(keys.filter((key) => !(key in own))).toEqual([]);
  });

  it.each(languages)('have words for every reason a sign-in fails (%s)', (language) => {
    const own = textsOf('Modules/Audit/web/src', language);
    const source = readFileSync(
      join(dotnet, 'AspNetCore/Moderato.AspNetCore.Bff/LocalSignIn.cs'),
      'utf8',
    );
    // Every lower-case literal in the class that checks the password is a reason.
    const checker = /class LocalSignIn<TUser>.*?^}/ms.exec(source)?.[0] ?? '';
    const local = [...checker.matchAll(/"([a-z][a-z-]+)"/g)].map(([, reason]) => reason ?? '');
    const others = [
      'disabled',
      'other-tenant',
      'refused',
      'tenant-suspended',
      'unknown',
      'unknown-tenant',
    ];
    expect(local.toSorted()).toEqual([
      'empty',
      'locked-out',
      'not-allowed',
      'two-factor-unsupported',
      'unknown-user',
      'wrong-password',
    ]);
    expect(
      [...local, ...others].filter(
        (reason) => !own[`audit.security.sign-in-failed.reason.${reason}`],
      ),
    ).toEqual([]);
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
