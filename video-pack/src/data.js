import { calibrateCalendar } from './timing.js';

// Lookups over a chronicle export. Pure functions: used by the templates and the Node scripts alike.
// Accepts the mod's export (export_version 1, docs/SPEC-video-feature/schemas) and the epilogue demo's older draft.

const DEMO_CARDS = {
  Imperial: 'imperial', Choral: 'choral', Independence: 'independence', IndependenceTotal: 'independence-total',
  Resistance: 'resistance', Silenced: 'silenced',
};

// Default colours for looks without them: the chronicle has no colours yet (plan §7), so each pawn gets one by index.
const SKINS = ['#e8c1a0', '#c89670', '#a8704c', '#f0d0b4', '#7a4e34', '#d9a882'];
const HAIRS = ['#2b2420', '#6b4a2a', '#c0582e', '#1c1612', '#8e8a86', '#e8e2d0'];
const CLOTHES = [['#5d6b52', '#46523e'], ['#6a5a42', '#4e4230'], ['#4a5a6e', '#384658'], ['#7a5a3a', '#5e4430']];
export const paletteFor = (i) => ({ skin: SKINS[i % 6], hair: HAIRS[(i * 5) % 6], apparel_colours: CLOTHES[i % 4] });

/** The correspondent's look when the chronicle has none: the RCN reporter style, with her microphone. */
export const REPORTER_LOOK = { skin: '#e8c1a0', hair: '#6b4a2a', hair_style: 'long', apparel: 'suit', apparel_colours: ['#2c3c58', '#223049'], accent: '#c8312b', gear: 'mic' };

/** Game text without rich-text markup: Dev Mode's grey source tag goes whole (exports before the mod stripped it). */
export const plain = (text) => text
  .replace(/\s*<color=#a0a0a0>\([^)]*\)<\/color>/g, '')
  .replace(/<\/?(?:color|b|i|size)(?:=[^>]*)?>/g, '')
  .replace(/\r\n/g, '\n')
  .trim();

// Kinds as a letter's label would read them.
const KIND_TITLE = {
  TitleGranted: 'Title granted', Independence: 'Independence', CrisisBegan: 'The crisis', Death: 'Death',
  WarInHeaven: 'War in Heaven', Raid: 'Raid', Empire: 'The Empire', HollowChoir: 'The Hollow Choir', Choir: 'The Hollow Choir',
  PlotHint: 'Word on the rim', PlotResolved: 'Resolved', Joined: 'Joined', LeaderDied: 'A leader dies',
  RelationChanged: 'Relations', ConditionStarted: 'Weather', ConditionEnded: 'Weather', ReporterDied: 'The Dispatch',
  ReporterEditorial: 'The Dispatch', Answer: 'The colony answers', Founding: 'Colony founded', PowerWoke: 'A power wakes',
  Siege: 'Siege', CapitalFell: 'Capital fallen', TreatyRefused: 'Treaty', FinalPush: 'Final push', Ending: 'Ending',
};

/** A short title for an entry's card or letter: a plot beat's own label, else its kind in words. */
export const entryTitle = (e) => {
  if (!e) return '';
  if (e.beat) { const b = e.beat.replace(/^[^:]+:\s*/, ''); return b.charAt(0).toUpperCase() + b.slice(1); }
  return KIND_TITLE[e.kind] || (e.kind || e.type || '').replace(/([a-z])([A-Z])/g, '$1 $2');
};

/** Brings an older or newer export to the shape the templates read. Returns a new object. */
export const normalize = (input) => {
  const c = JSON.parse(JSON.stringify(input));
  const h = c.header;
  h.card ??= DEMO_CARDS[h.ending] || 'story-so-far';
  h.card_title ??= h.ending_title || h.card;
  h.reporter ??= { name: 'Our correspondent', outlet: 'the Rim Dispatch', pronoun: 'she' };
  if (c.sealed && typeof c.sealed.ending === 'string') c.sealed.ending = { id: h.card, title: c.sealed.ending_title || h.card_title };
  if (c.sealed) c.sealed.ending_title ??= c.sealed.ending?.title;
  h.ended ??= c.sealed ? { day: c.sealed.day, date: c.sealed.date || '' } : h.exported || h.founded;
  c.factions ??= [];
  c.entries ??= [];
  c.world ??= { home: null, places: [] };
  c.world.places ??= [];
  for (const p of c.pawns ?? []) {
    p.traits ??= [];
    p.backstory ??= '';
    if (!p.died && p.died_day != null) p.died = { day: p.died_day };
  }
  for (const e of c.entries) {
    if (e.type === 'bulletin') e.ticker ??= [e.headline].filter(Boolean);
    if (typeof e.text === 'string') e.text = plain(e.text);
  }
  return c;
};

export const makeData = (raw) => {
  const chronicle = normalize(raw);
  calibrateCalendar(chronicle.header);
  const byId = {};
  chronicle.pawns.forEach((p, i) => { byId[p.id] = { ...p, type: 'pawn', index: i }; });
  for (const f of chronicle.factions) byId[f.id] = { ...f, type: 'faction' };
  for (const e of chronicle.entries) byId[e.id] = e;
  const reporterId = chronicle.header.reporter.pawn;
  const appearanceOf = (pawnId, atDay = Infinity) => {
    const id = pawnId === 'reporter' && reporterId ? reporterId : pawnId;
    const looks = chronicle.entries
      .filter((e) => e.type === 'appearance' && e.pawn === id && e.day <= atDay)
      .sort((a, b) => a.day - b.day);
    const look = looks[looks.length - 1] || chronicle.entries.find((e) => e.type === 'appearance' && e.pawn === id);
    if (!look) return pawnId === 'reporter' ? REPORTER_LOOK : { ...paletteFor(byId[id]?.index ?? 0), hair_style: 'short', apparel: 'tunic', gear: 'none' };
    return { ...paletteFor(byId[id]?.index ?? 0), ...(pawnId === 'reporter' ? { gear: 'mic', accent: '#c8312b' } : {}), ...look };
  };
  /** The colony's [day, population, wealth] rows: a history entry by id, else every colony sample. */
  const historySeries = (id) => {
    if (id && byId[id]?.series) return byId[id].series;
    const rows = chronicle.entries.filter((e) => e.type === 'colony').map((e) => [e.day, e.population, e.wealth]);
    if (rows.length === 0) rows.push([chronicle.header.founded?.day ?? 0, chronicle.header.roster_final ?? 0, 0]);
    if (rows.length === 1) rows.push([chronicle.header.ended?.day ?? rows[0][0] + 1, rows[0][1], rows[0][2]]);
    return rows;
  };
  return {
    chronicle,
    byId,
    header: chronicle.header,
    reporter: chronicle.header.reporter,
    appearanceOf,
    historySeries,
    factionOf: (id) => byId[id],
    resolve: (path) => path.split('.').reduce((o, k) => (o == null ? o : o[k]), chronicle),
    epilogueParagraphs: () => (chronicle.sealed?.epilogue?.text || '').split(/\n\s*\n/).map((p) => p.trim()).filter(Boolean),
    /** Every entity name, for the invented-names check. */
    names: () => [
      ...chronicle.pawns.map((p) => p.name),
      ...chronicle.factions.flatMap((f) => [f.name, f.name.replace(/^The /, ''), f.self_name].filter(Boolean)),
      ...chronicle.world.places.map((p) => p.name).filter(Boolean),
      chronicle.header.colony,
      chronicle.header.reporter.name,
    ],
  };
};

/** The day a shot is "set" on: its latest referenced entry. */
export const shotDay = (shot, data) => {
  const s = shot.slots;
  const ids = [s.event, s.bulletin, s.report, ...(s.events || [])].filter(Boolean);
  const days = ids.map((id) => data.byId[id]?.day).filter((d) => d != null);
  if (['ending_card', 'memorial_roll', 'credits', 'last_bulletin'].includes(shot.template))
    return data.chronicle.sealed?.day ?? data.header.ended?.day ?? null;
  return days.length ? Math.max(...days) : null;
};

/** Events referenced by a shot, in order. */
export const shotEvents = (shot, data) => {
  const s = shot.slots;
  return [s.event, ...(s.events || [])].filter(Boolean).map((id) => data.byId[id]).filter(Boolean);
};
