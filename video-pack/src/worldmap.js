// The video's world map (plan V12b): where the colony, the powers' capitals and their towns go, from the export's
// world section. The colony sits in the middle; everything else by its real bearing (degrees clockwise from north) and
// distance in tiles. Exports without a world section get a seeded layout that still follows any direction the news
// names ("woke in the north"). Pure functions: used by the templates and the Node scripts alike.

export const CENTRE = { x: 960, y: 540 };
const RX = 760;
const RY_NORTH = 360; // the event box sits top-left
const RY_SOUTH = 250; // the captions run along the bottom

const COMPASS = { north: 0, 'north-east': 45, east: 90, 'south-east': 135, south: 180, 'south-west': 225, west: 270, 'north-west': 315 };

/** A stable 32-bit seed from a string (FNV-1a). */
export const seedOf = (text) => {
  let h = 2166136261;
  for (const ch of String(text)) {
    h ^= ch.charCodeAt(0);
    h = Math.imul(h, 16777619);
  }
  return h >>> 0;
};

/** A seeded random number generator (mulberry32): returns 0–1. */
export const random = (seed) => () => {
  seed = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};

/** The first compass direction a text names, as a heading, or null. */
export const headingIn = (text) => {
  const m = /\b(north|south)[- ]?(east|west)\b|\b(north|south|east|west)\b/i.exec(text || '');
  if (!m) return null;
  const word = m[1] ? `${m[1]}-${m[2]}` : m[3];
  return COMPASS[word.toLowerCase()];
};

export const angleBetween = (a, b) => Math.abs((((a - b) % 360) + 540) % 360 - 180);

/** A heading and distance as a point on the 1920×1080 map. The south half is squeezed and the corners the overlays
 * use are kept clear (the event box top-left, the letters bottom-right), so every place and its label shows; the
 * bearing still reads the right way round. */
export const project = (heading, distance, maxDistance) => {
  const k = 0.3 + 0.7 * Math.min(1, (distance || 0) / maxDistance);
  const a = (heading * Math.PI) / 180;
  const north = Math.cos(a) > 0;
  let x = CENTRE.x + Math.sin(a) * k * RX;
  let y = CENTRE.y - Math.cos(a) * k * (north ? RY_NORTH : RY_SOUTH);
  if (x < 860 && y < 290) y = 290;
  if (x > 1560 && y > 620) x = 1560;
  return { x, y };
};

/** Projects the places, capitals first, nudging each (nearer, farther, or a few degrees round, never more than 25°)
 * until it's clear of the colony and the places already set, so no marker or label sits on another; when nothing is
 * clear, the spot with the most room. */
const spaced = (places, maxDistance) => {
  const set = [{ x: CENTRE.x, y: CENTRE.y }];
  const room = (pt) => Math.min(...set.map((q) => Math.max(Math.abs(q.x - pt.x) / 150, Math.abs(q.y - pt.y) / 70)));
  const order = [...places].sort((a, b) => (a.kind === 'capital' ? 0 : 1) - (b.kind === 'capital' ? 0 : 1));
  const out = new Map();
  for (const p of order) {
    let best = null, bestRoom = -1;
    search: for (const turn of [0, 12, -12, 25, -25]) {
      for (const step of [0, -0.15, 0.15, -0.3, 0.3, -0.45]) {
        const pt = project(p.heading + turn, Math.max(0, (p.distance || 0) + step * maxDistance), maxDistance);
        const r = room(pt);
        if (r > bestRoom) { best = pt; bestRoom = r; }
        if (r >= 1) break search;
      }
    }
    set.push(best);
    out.set(p.id, { ...p, ...best });
  }
  return places.map((p) => out.get(p.id));
};

/**
 * The map's layout for an export (makeData's data): the seed, the powers in the story, and the places with their
 * screen positions. ownerAt(place, day) is the place's owner on that day (null before it was seen or once gone);
 * powerAt(place, day) that owner's power, if any.
 */
export const layout = (data) => {
  const c = data.chronicle;
  const seed = seedOf(c.header.colony_id || c.header.colony || 'colony');
  const r = random(seed);
  const powerOfFaction = (id) => c.factions.find((f) => f.id === id)?.power || null;
  const powerEntries = (pw) => c.entries.filter((e) => e.type === 'power' && e.power === pw);
  let places = (c.world?.places || []).filter((p) => p.heading != null).map((p) => ({ ...p }));
  const powers = ['empire', 'choir'].filter((pw) =>
    powerEntries(pw).length > 0 || places.some((p) => (p.owners || []).some((o) => powerOfFaction(o.faction) === pw)));

  if (places.length === 0) {
    const used = [];
    for (const pw of powers) {
      const faction = c.factions.find((f) => f.power === pw);
      const named = powerEntries(pw).map((e) => headingIn(e.text)).find((h) => h != null);
      let heading = named ?? Math.floor(r() * 360);
      for (let i = 0; named == null && i < 8 && used.some((u) => angleBetween(u, heading) < 100); i++) heading = (heading + 97) % 360;
      used.push(heading);
      const day = powerEntries(pw)[0]?.day ?? 0;
      places.push({
        id: `seeded-${pw}`, name: faction?.name || pw, kind: 'capital', heading, distance: 60 + Math.floor(r() * 40),
        faction: faction?.id, owners: [{ faction: faction?.id, day }], first_day: day,
      });
    }
  }

  const maxDistance = Math.max(60, ...places.map((p) => p.distance || 0));
  places = spaced(places, maxDistance);
  const ownerAt = (p, day) => {
    if (p.gone_day != null && day >= p.gone_day) return null;
    const owners = (p.owners || []).filter((o) => o.day <= day);
    return owners.length ? owners[owners.length - 1].faction : null;
  };
  return {
    seed, powers, places, maxDistance,
    ownerAt,
    powerAt: (p, day) => powerOfFaction(ownerAt(p, day)),
    /** Lost to the story: gone by this day, and once a power's. */
    goneAt: (p, day) => p.gone_day != null && day >= p.gone_day,
  };
};

/** The home tile's look: terrain colours by biome, whether there's sea near the colony, how hilly it is. */
export const homeLook = (home) => {
  const biome = (home?.biome || '').toLowerCase();
  const terrain =
    /ice|tundra|glacial/.test(biome) ? { plain: '#8a918a', forest: '#5e6b62', tundra: '#a3aaa6', mountain: '#7a756e' }
    : /desert|arid|scrub|shrub/.test(biome) ? { plain: '#8c7a52', forest: '#6b6a45', tundra: '#9c8b62', mountain: '#7a6550' }
    : /tropical|jungle|swamp|rainforest/.test(biome) ? { plain: '#4e6e3e', forest: '#2f5a32', tundra: '#6b7a5a', mountain: '#5e5a4a' }
    : /boreal|taiga/.test(biome) ? { plain: '#55664a', forest: '#34503c', tundra: '#7c8478', mountain: '#6e655a' }
    : { plain: '#5c6a45', forest: '#3f5a3a', tundra: '#7c8478', mountain: '#6e655a' };
  const hills = { Flat: 0, SmallHills: 0.04, LargeHills: 0.08, Mountainous: 0.14, Impassable: 0.18 }[home?.hills] ?? 0.04;
  return { terrain: { sea: '#16222e', ...terrain }, coastal: !!home?.coastal, hills };
};
