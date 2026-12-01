// Tests for src/worldmap.js (the video's map, plan V12b). Run: npm test
import assert from 'node:assert/strict';
import { test } from 'node:test';
import { makeData } from '../src/data.js';
import { CENTRE, headingIn, layout, project } from '../src/worldmap.js';

const exportWith = (extra) => ({
  header: { colony: 'Ashford', colony_id: 'ashford-1a2b', founded: { day: 0 }, reporter: { name: 'Ilse Varrow', outlet: 'the Rim Dispatch' } },
  factions: [{ id: 'faction-7', name: 'The Sun Throne', kind: 'Empire', power: 'empire' }, { id: 'faction-9', name: 'the Hollow Choir', kind: 'Choir', power: 'choir' }],
  pawns: [],
  entries: [],
  ...extra,
});

test('headingIn reads the first compass word', () => {
  assert.equal(headingIn('The Sun Throne woke in the north and sent envoys'), 0);
  assert.equal(headingIn('raiders came from the South-West'), 225);
  assert.equal(headingIn('sang in the hills to the north east'), 45);
  assert.equal(headingIn('nothing here; northern lights'), null);
});

test('project puts north up, east right', () => {
  const n = project(0, 50, 100), e = project(90, 50, 100), s = project(180, 50, 100), w = project(270, 50, 100);
  assert.ok(n.y < CENTRE.y && Math.abs(n.x - CENTRE.x) < 1);
  assert.ok(e.x > CENTRE.x && Math.abs(e.y - CENTRE.y) < 1);
  assert.ok(s.y > CENTRE.y);
  assert.ok(w.x < CENTRE.x);
});

test('places come from the world section, owners by day', () => {
  const data = makeData(exportWith({
    entries: [{ type: 'power', id: 'event-0003', day: 4, power: 'empire', text: 'The Sun Throne woke.' }],
    world: { home: null, places: [
      { id: 'place-301', name: 'Aurelian Seat', kind: 'capital', heading: 270, distance: 80, first_day: 4, owners: [{ faction: 'faction-7', day: 4 }] },
      { id: 'place-303', name: 'Saint Orrin', kind: 'town', heading: 300, distance: 50, first_day: 4, owners: [{ faction: 'faction-7', day: 4 }, { faction: 'faction-9', day: 60 }] },
    ] },
  }));
  const lay = layout(data);
  const seat = lay.places.find((p) => p.id === 'place-301');
  assert.ok(seat.x < CENTRE.x - 300, 'the west is on the left');
  const orrin = lay.places.find((p) => p.id === 'place-303');
  assert.equal(lay.powerAt(orrin, 10), 'empire');
  assert.equal(lay.powerAt(orrin, 60), 'choir');
  assert.equal(lay.powerAt(orrin, 2), null);
  assert.deepEqual(lay.powers, ['empire', 'choir']);
});

test('an export without a world section follows the direction its news names, and shows only the powers in it', () => {
  const data = makeData(exportWith({ entries: [{ type: 'power', id: 'event-0003', day: 4, power: 'empire', text: 'The Sun Throne woke in the north.' }] }));
  const lay = layout(data);
  assert.deepEqual(lay.powers, ['empire']);
  assert.equal(lay.places.length, 1);
  assert.equal(lay.places[0].heading, 0);
  assert.ok(lay.places[0].y < CENTRE.y);
});

test('the same colony gets the same map; another gets another', () => {
  const a = layout(makeData(exportWith({ entries: [{ type: 'power', id: 'e1', day: 1, power: 'choir', text: 'The Choir sang.' }] })));
  const b = layout(makeData(exportWith({ entries: [{ type: 'power', id: 'e1', day: 1, power: 'choir', text: 'The Choir sang.' }] })));
  assert.equal(a.seed, b.seed);
  assert.deepEqual(a.places, b.places);
  const other = makeData(exportWith({ entries: [{ type: 'power', id: 'e1', day: 1, power: 'choir', text: 'The Choir sang.' }] }));
  other.chronicle.header.colony_id = 'marrow-hold-9f00';
  assert.notEqual(layout(other).seed, a.seed);
});
