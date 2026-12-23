// #396: an inline projection in a read store has one caller; shared → a named row type in <Aggregate>Mappings.
import { test, describe } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { repoRoot } from '../lib/paths.mjs';
import { walk } from '../lib/walk.mjs';
import { sharedInlineProjections } from '../lib/read-stores.mjs';

const store = (projection) => ['Infrastructure.Database/SeatReadStore.cs',
  `public sealed class SeatReadStore : ISeatReadStore {\n public Task<PagedResult<Seat>> FindAsync(\n Q q) => db.Seats.Select(${projection}); }`];
const port = ['Application/ISeatReadStore.cs', 'public interface ISeatReadStore { Task<PagedResult<Seat>> FindAsync(Q q); }'];
const caller = (name) => [`Application/${name}.cs`, `class ${name}(ISeatReadStore seats) { Run() => seats.FindAsync(q); }`];

describe('sharedInlineProjections', () => {
  test('an inline projection for one caller is allowed', () =>
    assert.deepEqual(sharedInlineProjections([port, store('s => new Seat { Id = s.Id }'), caller('FindSeatsHandler')]), []));
  test('an inline projection for two callers is a violation', () =>
    assert.deepEqual(
      sharedInlineProjections([port, store('s => new Seat { Id = s.Id }'), caller('FindSeatsHandler'), caller('HoldSeatHandler')]),
      ['Infrastructure.Database/SeatReadStore.cs: FindAsync projects inline for 2 callers']));
  test('a projection from the mappings may be shared', () =>
    assert.deepEqual(
      sharedInlineProjections([port, store('SeatMappings.ToListItem'), caller('FindSeatsHandler'), caller('HoldSeatHandler')]), []));
});

for (const dir of ['tests/Banking', 'samples/Ticketing', 'templates']) {
  test(`${dir} shares no inline projection`, () => {
    const root = join(repoRoot(import.meta.url), '..', dir);
    const files = walk(root, { skip: ['bin', 'obj', 'artifacts', 'node_modules', '.nuget-local-packages'] })
      .filter((file) => file.endsWith('.cs')).map((file) => [file, readFileSync(join(root, file), 'utf8')]);
    assert.ok(files.length > 10, `${dir}: C# files read`);
    assert.deepEqual(sharedInlineProjections(files), []);
  });
}
