import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { selectTags } from '../../templates/app/scripts/e2e/affected-tags.mjs';

const areas = {
  all: ['src/Ticketing.Host/', 'src/web/packages/', 'src/web/e2e/tests/shared/', 'pnpm-lock.yaml'],
  areas: {
    '@catalog': ['src/Catalog/', 'src/web/features/catalog/'],
    '@booking': ['src/Catalog/', 'src/Reservations/', 'src/web/features/booking/', 'src/web/e2e/tests/booking/'],
    '@backoffice': ['src/web/features/backoffice/'],
  },
};

describe('selectTags', () => {
  test('a changed module selects every area that depends on it', () =>
    assert.deepEqual(selectTags(['src/Catalog/Catalog.Api/Halls/AddHall/AddHallEndpoint.cs'], areas), ['@catalog', '@booking']));

  test('a changed frontend feature selects its own area', () =>
    assert.deepEqual(selectTags(['src/web/features/backoffice/src/halls.tsx'], areas), ['@backoffice']));

  test('a changed file in the end-to-end folder of a feature selects its area', () =>
    assert.deepEqual(selectTags(['src/web/e2e/tests/booking/pages/OrderPage.ts'], areas), ['@booking']));

  test('a change everything depends on selects every area', () =>
    assert.deepEqual(selectTags(['src/Ticketing.Host/Program.cs'], areas), ['@catalog', '@booking', '@backoffice']));

  test('an exact file entry matches only that file', () =>
    assert.deepEqual(selectTags(['pnpm-lock.yaml.bak'], areas), []));

  test('changes no area covers (docs, domain tests) select nothing', () =>
    assert.deepEqual(selectTags(['README.md', 'src/Catalog/Catalog.Domain.Tests/HallTests.cs', 'src/Catalog/Catalog.IntegrationTests/Halls/AddingAHall.cs'], areas), []));

  test('Windows separators match as well', () =>
    assert.deepEqual(selectTags(['src\\web\\features\\backoffice\\x.ts'], areas), ['@backoffice']));

  test('a tag that does not start with @ fails loudly', () =>
    assert.throws(() => selectTags([], { areas: { catalog: ['src/Catalog/'] } }), /@/));
});

test("the sample's copy is the template's script", () =>
  assert.equal(
    readFileSync(new URL('../../samples/Ticketing/scripts/e2e/affected-tags.mjs', import.meta.url), 'utf8'),
    readFileSync(new URL('../../templates/app/scripts/e2e/affected-tags.mjs', import.meta.url), 'utf8')));

describe('the areas.json of the app template', () => {
  const template = JSON.parse(readFileSync(new URL('../../templates/app/src/web/e2e/areas.json', import.meta.url), 'utf8'));

  test('a change to the home flow selects the @app area', () =>
    assert.deepEqual(selectTags(['src/web/e2e/tests/home/home.spec.ts'], template), ['@app']));

  test('a change the host depends on selects every area', () =>
    assert.deepEqual(selectTags(['src/ModeratoApp.Host/Program.cs'], template), ['@app', '@browser']));

  test('a change to a value the features share selects every area', () =>
    assert.deepEqual(selectTags(['src/web/shared/src/currency.ts'], template), ['@app', '@browser']));

  test('a change to docs selects nothing', () => assert.deepEqual(selectTags(['README.md'], template), []));
});
