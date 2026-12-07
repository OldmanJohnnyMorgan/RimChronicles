// Checks src/report-<name>.json before it is voiced and rendered.
//   node scripts/validate-report.mjs <name> [--transcript path/to/transcript.md]
// FAIL: something the template can't show (missing fields, text too long for its card, too many bullets).
// WARN: worth a look (the estimated length, things the voice may misread, names the transcript never mentions).
// Exit code 1 on any FAIL.
import { existsSync, readFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { SHORT, buildTimeline, spoken } from '../src/report-timeline.mjs';

const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const name = args.find((a) => !a.startsWith('--') && args[args.indexOf(a) - 1] !== '--transcript');
const tIdx = args.indexOf('--transcript');
const transcriptPath = tIdx >= 0 ? args[tIdx + 1] : null;
const file = name && resolve(root, `src/report-${name}.json`);
if (!name || !/^[a-z0-9-]+$/.test(name) || !existsSync(file)) {
  console.error('usage: node scripts/validate-report.mjs <name> [--transcript transcript.md]   (for src/report-<name>.json; name: a-z, 0-9, -)');
  process.exit(1);
}

let r;
try { r = JSON.parse(readFileSync(file, 'utf8')); } catch (e) { console.log(`FAIL  not valid JSON: ${e.message}`); process.exit(1); }
const fails = [], warns = [];
const fail = (m) => fails.push(m), warn = (m) => warns.push(m);
const str = (v) => typeof v === 'string' && v.trim().length > 0;
const words = (s) => s.trim().split(/\s+/).length;

// ── header ──
// Limits come from the template: Anton 92 px titles across 1060 px fit about 27 characters a line, two lines at most;
// Fira 36 px bullets about 55 a line; subtitles two lines of about 62 characters.
const LIMITS = { kicker: 24, title: 54, bullet: 52, bullets: 5, statNum: 5, statLabel: 22, line: 130, lineWarn: 110, ticker: 80, head: 44,
  quote: 150, quoteBy: 40, order: 46, orders: 5, tableLeft: 16, tableRight: 40, tableRows: 5, column: 20,
  compareLabel: 16, compareCell: 18, compareRows: 5, compareColumn: 16 };
if (!str(r.speakerLabel)) fail('speakerLabel is missing (the subtitle label, e.g. MORGAN)');
else if (r.speakerLabel !== r.speakerLabel.toUpperCase()) warn('speakerLabel is usually upper case (MORGAN)');
if (!str(r.reporter?.name) || !str(r.reporter?.title)) fail('reporter needs a name and a title');
if (r.reporter?.outfit != null && !['suit', 'commissar'].includes(r.reporter.outfit)) fail(`reporter.outfit "${r.reporter.outfit}" isn't one of suit, commissar`);
for (const k of ['dateline', 'location']) {
  if (!str(r[k])) fail(`${k} is missing`);
  else if (r[k].length > LIMITS.head) fail(`${k} is ${r[k].length} characters; the corner fits ${LIMITS.head}`);
}
if (!Array.isArray(r.ticker) || r.ticker.length < 3 || r.ticker.length > 8) fail('ticker needs 3–8 items');
else r.ticker.forEach((t, i) => { if (!str(t)) fail(`ticker item ${i + 1} is empty`); else if (t.length > LIMITS.ticker) warn(`ticker item ${i + 1} is long (${t.length} characters)`); });

// ── segments ──
if (!Array.isArray(r.segments) || r.segments.length < 3 || r.segments.length > 12) fail('segments: 3–12 stories');
const checkSegment = (seg, at) => {
  const c = seg.card || {};
  if (!str(c.kicker)) fail(`${at}: card.kicker is missing`);
  else {
    if (c.kicker.length > LIMITS.kicker) fail(`${at}: kicker "${c.kicker}" is ${c.kicker.length} characters (max ${LIMITS.kicker})`);
    if (c.kicker !== c.kicker.toUpperCase()) warn(`${at}: kickers are upper case`);
  }
  if (!str(c.title)) { if (!c.quote) fail(`${at}: card.title is missing (only a quote card may leave it out)`); }
  else if (c.title.length > LIMITS.title) fail(`${at}: title is ${c.title.length} characters; two lines fit about ${LIMITS.title}`);
  const bodies = ['bullets', 'stats', 'quote', 'orders', 'table', 'compare'].filter((k) => c[k] != null && !(Array.isArray(c[k]) && c[k].length === 0));
  if (bodies.length > 1) fail(`${at}: a card shows one of bullets, stats, quote, orders, table or compare, not ${bodies.join(' and ')}`);
  if (c.quote != null) {
    if (!str(c.quote?.text)) fail(`${at}: quote needs { "text": "…", "by": "who said it" }`);
    else if (c.quote.text.length > LIMITS.quote) fail(`${at}: quote is ${c.quote.text.length} characters (max ${LIMITS.quote}); trim it with …`);
    if (c.quote?.by != null && (!str(c.quote.by) || c.quote.by.length > LIMITS.quoteBy)) fail(`${at}: quote.by must be a name of at most ${LIMITS.quoteBy} characters`);
    else if (c.quote?.by == null) warn(`${at}: the quote has no "by"`);
  }
  if (c.orders != null) {
    if (!Array.isArray(c.orders) || c.orders.length < 1 || c.orders.length > LIMITS.orders) fail(`${at}: orders need 1–${LIMITS.orders} items`);
    else c.orders.forEach((o, j) => {
      if (!str(o?.text) || typeof o.done !== 'boolean') fail(`${at}: order ${j + 1} must be { "text": "…", "done": true|false }`);
      else if (o.text.length > LIMITS.order) fail(`${at}: order ${j + 1} is ${o.text.length} characters (max ${LIMITS.order})`);
    });
  }
  if (c.table != null) {
    if (!Array.isArray(c.table) || c.table.length < 2 || c.table.length > LIMITS.tableRows) fail(`${at}: table needs 2–${LIMITS.tableRows} rows`);
    else c.table.forEach((row, j) => {
      if (!Array.isArray(row) || row.length !== 2 || !str(row[0]) || !str(row[1])) fail(`${at}: table row ${j + 1} must be ["left", "right"]`);
      else {
        if (row[0].length > LIMITS.tableLeft) fail(`${at}: table row ${j + 1} left cell is ${row[0].length} characters (max ${LIMITS.tableLeft})`);
        if (row[1].length > LIMITS.tableRight) fail(`${at}: table row ${j + 1} right cell is ${row[1].length} characters (max ${LIMITS.tableRight})`);
      }
    });
    if (c.columns != null && (!Array.isArray(c.columns) || c.columns.length !== 2 || !c.columns.every((h) => str(h) && h.length <= LIMITS.column)))
      fail(`${at}: columns must be two headings of at most ${LIMITS.column} characters`);
  } else if (c.columns != null) warn(`${at}: columns are only shown on a table card`);
  if (c.compare != null) {
    const cmp = c.compare;
    if (!Array.isArray(cmp?.columns) || cmp.columns.length !== 2 || !cmp.columns.every((h) => str(h) && h.length <= LIMITS.compareColumn))
      fail(`${at}: compare.columns must be the two things compared, each at most ${LIMITS.compareColumn} characters`);
    if (!Array.isArray(cmp?.rows) || cmp.rows.length < 2 || cmp.rows.length > LIMITS.compareRows) fail(`${at}: compare needs 2–${LIMITS.compareRows} rows`);
    else cmp.rows.forEach((row, j) => {
      if (!Array.isArray(row) || row.length !== 3 || !row.every(str)) fail(`${at}: compare row ${j + 1} must be ["label", "first", "second"]`);
      else {
        if (row[0].length > LIMITS.compareLabel) fail(`${at}: compare row ${j + 1} label is ${row[0].length} characters (max ${LIMITS.compareLabel})`);
        [1, 2].forEach((k) => { if (row[k].length > LIMITS.compareCell) fail(`${at}: compare row ${j + 1} cell "${row[k]}" is ${row[k].length} characters (max ${LIMITS.compareCell})`); });
      }
    });
  }
  if (c.bullets) {
    if (!Array.isArray(c.bullets)) fail(`${at}: bullets must be a list`);
    else {
      if (c.bullets.length > LIMITS.bullets) fail(`${at}: ${c.bullets.length} bullets; the card fits ${LIMITS.bullets}`);
      c.bullets.forEach((b, j) => { if (!str(b)) fail(`${at}: bullet ${j + 1} is empty`); else if (b.length > LIMITS.bullet) fail(`${at}: bullet ${j + 1} is ${b.length} characters (max ${LIMITS.bullet})`); });
    }
  }
  if (c.stats) {
    if (!Array.isArray(c.stats) || c.stats.length !== 4) fail(`${at}: stats need exactly 4 [number, label] pairs`);
    else c.stats.forEach((s, j) => {
      if (!Array.isArray(s) || s.length !== 2 || !str(s[0]) || !str(s[1])) fail(`${at}: stat ${j + 1} must be ["number", "label"]`);
      else {
        if (s[0].length > LIMITS.statNum) fail(`${at}: stat ${j + 1} number "${s[0]}" is too wide (max ${LIMITS.statNum} characters)`);
        if (s[1].length > LIMITS.statLabel) fail(`${at}: stat ${j + 1} label is ${s[1].length} characters (max ${LIMITS.statLabel})`);
      }
    });
  }
  if (!Array.isArray(seg.lines) || seg.lines.length < 1 || seg.lines.length > 3) fail(`${at}: 1–3 lines`);
  else seg.lines.forEach((l, j) => {
    if (!str(l)) return fail(`${at}: line ${j + 1} is empty`);
    if (l.length > LIMITS.line) fail(`${at}: line ${j + 1} is ${l.length} characters; the subtitle fits about ${LIMITS.line}. Split it.`);
    else if (l.length > LIMITS.lineWarn) warn(`${at}: line ${j + 1} is long (${l.length} characters, ${words(l)} words)`);
  });
};
(r.segments || []).forEach((seg, i) => checkSegment(seg, `segment ${i + 1}`));

// ── the vertical short (optional): a ~30 s breaking-news trailer, its own cards and lines ──
if (r.short != null) {
  const ss = r.short.segments;
  if (!Array.isArray(ss) || ss.length < 2 || ss.length > 7) fail('short.segments: 2–7 stories');
  else ss.forEach((seg, i) => {
    checkSegment(seg, `short ${i + 1}`);
    (seg.pawns || []).forEach((p) => { if (!(r.cast || {})[p?.look || p?.name]) fail(`short ${i + 1}: "${p?.look || p?.name}" isn't in the cast`); });
    if ((seg.pawns || []).length > 7) fail(`short ${i + 1}: ${seg.pawns.length} portraits; a card fits 7`);
    // The short's big type: titles of about 22 characters a line, bullets wrap past about 46. Above Johnny's head
    // there's room for about five rows (a title line or a bullet); portraits take two.
    const c = seg.card || {};
    const tl = (c.title || '').split(/\s+/).reduce((acc, w) => { const [n, cur] = acc; return cur && cur + 1 + w.length > 22 ? [n + 1, w.length] : [n, cur + (cur ? 1 : 0) + w.length]; }, [c.title ? 1 : 0, 0])[0];
    const rows = tl + (c.bullets || []).reduce((n, b) => n + (b.length > 46 ? 2 : 1), 0) + (seg.pawns?.length ? 2 : 0)
      + (c.compare?.rows?.length || 0) * 0.7 + (c.table?.length || 0) * 0.8 + (c.orders?.length || 0) * 0.9 + (c.stats ? 2 : 0);
    if (rows > 5.5) fail(`short ${i + 1}: the card runs into Johnny's head in the short (${tl} title line(s) and ${(c.bullets || []).length} bullet(s)): shorten the title to one line or drop bullets`);
  });
  if (Array.isArray(ss)) {
    const st = buildTimeline(r, null, SHORT).total;
    if (st > 60) fail(`the short is about ${Math.round(st)} s; Shorts and TikTok want under 60 (aim for about 30)`);
    else if (st < 20 || st > 40) warn(`the short is about ${Math.round(st)} s at the estimated pace (aim for 25–35)`);
  }
}

// ── colonists ──
// cast: { name: look }, drawn by src/Colonist.jsx; a segment's pawns: [{ name, dead?, note?, look? }] appear on its card
// (look: another cast key to draw, e.g. the same colonist as they looked in an earlier run).
const ENUMS = {
  hair_style: ['short', 'crop', 'long', 'bun', 'parted', 'bald'], headgear: ['cowboy', 'combat-helmet', 'peaked-cap'],
  apparel: ['duster', 'armor', 'coat', 'tunic', 'suit', 'greatcoat'], body: ['normal', 'fat', 'thin'],
  gear: ['rifle', 'charge-rifle', 'spear', 'sword', 'pistol', 'smg'],
};
const COLOURS = ['skin', 'hair', 'beard', 'headgear_colour', 'apparel_colour', 'shirt', 'accent', 'fur'];
for (const [who, look] of Object.entries(r.cast || {})) {
  for (const [k, allowed] of Object.entries(ENUMS)) if (look[k] != null && !allowed.includes(look[k])) fail(`cast "${who}": ${k} "${look[k]}" isn't one of ${allowed.join(', ')}`);
  for (const k of COLOURS) if (look[k] != null && !/^#[0-9a-fA-F]{6}$/.test(look[k])) fail(`cast "${who}": ${k} must be a colour like #a5622e`);
  for (const k of Object.keys(look)) if (!ENUMS[k] && !COLOURS.includes(k)) warn(`cast "${who}": "${k}" isn't drawn`);
}
// Where a card's content ends, from the template's sizes: kicker 45 px, title lines of about 27 characters at 94 px,
// bullets 56 px each, stats 184 px, portraits 210 px (230 with notes). The subtitles start about 855 px down.
const titleLines = (t) => {
  let lines = 1, cur = 0;
  for (const w of (t || '').split(/\s+/)) { if (cur && cur + 1 + w.length > 27) { lines++; cur = w.length; } else cur += (cur ? 1 : 0) + w.length; }
  return lines;
};
(r.segments || []).forEach((seg, i) => {
  if (!seg.pawns) return;
  const at = `segment ${i + 1}`;
  if (!Array.isArray(seg.pawns)) return fail(`${at}: pawns must be a list of { name, dead?, note? }`);
  if (seg.pawns.length > 7) fail(`${at}: ${seg.pawns.length} portraits; a card fits 7`);
  seg.pawns.forEach((p) => {
    if (!p || !str(p.name)) return fail(`${at}: a pawn needs a name`);
    if (p.look != null && !str(p.look)) fail(`${at}: ${p.name}'s look must be a cast name`);
    if (!(r.cast || {})[p.look || p.name]) fail(`${at}: "${p.look || p.name}" isn't in the cast (add how they look, or remove them)`);
    if (p.note && p.note.length > 16) warn(`${at}: ${p.name}'s note is long (${p.note.length} characters; about 16 fit)`);
  });
  const c = seg.card || {};
  const quoteLines = c.quote?.text ? Math.ceil(c.quote.text.length / 40) : 0;
  const bottom = 210 + 45 + (c.title ? 18 + 94 * titleLines(c.title) : 0)
    + (c.bullets?.length ? 26 + 56 * c.bullets.length - 12 : 0) + (c.stats ? 184 : 0)
    + (quoteLines ? 26 + 59 * quoteLines + (c.quote.by ? 52 : 0) : 0)
    + (c.orders?.length ? 26 + 54 * c.orders.length - 14 : 0)
    + (c.table?.length ? 30 + (c.columns ? 40 : 0) + 54 * c.table.length : 0)
    + (c.compare?.rows?.length ? 26 + 56 + 4 + 54 * c.compare.rows.length : 0)
    + (seg.pawns.length ? (seg.pawns.some((p) => p.note) ? 230 : 210) : 0);
  if (bottom > 855) fail(`${at}: the portraits would run into the subtitles (card ends near ${bottom} px, limit 855). Shorten the title to one line or drop bullets.`);
});

// ── what the voice reads ──
const allLines = (r.segments || []).flatMap((s) => s.lines || []).filter(str);
const shortSegs = Array.isArray(r.short?.segments) ? r.short.segments : [];
const shortLines = shortSegs.flatMap((s) => s.lines || []).filter(str);
const voicedLines = [...allLines, ...shortLines];
const said = voicedLines.map((l) => spoken(l, r));
for (const [k, v] of Object.entries(r.pronounce || {})) {
  if (!str(v)) fail(`pronounce "${k}" has no spoken form`);
  if (!voicedLines.some((l) => l.includes(k))) warn(`pronounce "${k}" isn't in any line`);
}
said.forEach((l, i) => {
  const risky = l.match(/\d+\.\d+|\d+%|[~&@#/]|\b[A-Z]{2,}\b(?<!\bRCN\b)/g);
  if (risky) warn(`the voice may misread ${[...new Set(risky)].map((x) => `"${x}"`).join(', ')} in "${voicedLines[i].slice(0, 60)}…": add a pronounce entry`);
  if (/\bthe rim\b/.test(l)) warn(`"the rim" is spelled "the Rim" in RCN reports: "${voicedLines[i].slice(0, 60)}…"`);
});
if (allLines.length && !/I'm .+ and this is Rim Chronicle News|this is Rim Chronicle News/i.test(allLines[0])) warn('the first line usually opens the broadcast ("Good evening. I\'m …, and this is Rim Chronicle News.")');
if (allLines.length && !/For Rim Chronicle News/i.test(allLines[allLines.length - 1])) warn('the last line usually signs off ("For Rim Chronicle News, I\'m …")');

// ── names the transcript never mentions ──
if (transcriptPath) {
  if (!existsSync(transcriptPath)) fail(`transcript not found: ${transcriptPath}`);
  else {
    const t = readFileSync(transcriptPath, 'utf8').toLowerCase();
    const tWords = new Set(t.match(/[a-z][a-z'’-]+/g) || []);
    const shown = [...voicedLines, ...(r.ticker || []), ...[...(r.segments || []), ...shortSegs].flatMap((s) => [s.card?.title, ...(s.card?.bullets || []),
      ...(s.card?.orders || []).map((o) => o?.text), ...(s.card?.table || []).flat(), ...(s.card?.compare?.rows || []).flat()]).filter(str)];
    // A quote is the creator's own words: each piece between "…" should appear in the transcript as said.
    const norm = (x) => x.toLowerCase().replace(/[’]/g, "'").replace(/[^a-z0-9' ]+/g, ' ').replace(/\s+/g, ' ').trim();
    const tNorm = norm(t);
    [...(r.segments || []), ...shortSegs].forEach((s, i) => {
      const q = s.card?.quote?.text;
      if (!str(q)) return;
      const missing = q.split(/…|\.\.\./).map(norm).filter((piece) => piece && !tNorm.includes(piece));
      const at = i < (r.segments || []).length ? `segment ${i + 1}` : `short ${i + 1 - (r.segments || []).length}`;
      if (missing.length) warn(`${at}: the quote isn't word for word in the transcript ("${missing[0].slice(0, 50)}…"); quote the creator exactly`);
    });
    const COMMON = new Set(['Good', 'Tonight', 'The', 'A', 'An', 'And', 'But', 'For', 'Their', 'Sources', 'Six', 'Every', 'Rim', 'Chronicle', 'News',
      'RimWorld', 'RCN', 'Stay', 'In', 'On', 'At', 'It', 'He', 'She', 'They', 'We', 'I', 'This', 'That', 'End', 'Day', 'One', 'Two', 'Three', 'Newcomer',
      'Mortar', 'Status', 'Empire', 'Storyteller']);
    const reporterWords = new Set((r.reporter?.name || '').split(/\s+/));
    // Candidate names: capitalised words that don't start a sentence or a bullet piece ("Rhonda · 17 · tank").
    const candidates = new Set();
    for (const str_ of shown)
      for (const piece of str_.split(/[.!?:;·•—–]\s*/))
        (piece.trim().match(/[A-Za-z][A-Za-z'’]*/g) || []).slice(1).forEach((w) => { if (/^[A-Z]/.test(w)) candidates.add(w.replace(/['’]s$/, '')); });
    const lev = (a, b) => {
      const d = Array.from({ length: a.length + 1 }, (_, i) => [i, ...Array(b.length).fill(0)]);
      for (let j = 1; j <= b.length; j++) d[0][j] = j;
      for (let i = 1; i <= a.length; i++) for (let j = 1; j <= b.length; j++)
        d[i][j] = Math.min(d[i - 1][j] + 1, d[i][j - 1] + 1, d[i - 1][j - 1] + (a[i - 1] === b[j - 1] ? 0 : 1));
      return d[a.length][b.length];
    };
    const unknown = [];
    for (const w of candidates) {
      const lw = w.toLowerCase();
      if (COMMON.has(w) || reporterWords.has(w) || tWords.has(lw) || /['’]/.test(w)) continue;
      // A likely mishearing: the transcript has a word this one starts with (Stew / Stewart), or a close spelling.
      let hint = [...tWords].find((tw) => tw.length >= 4 && (lw.startsWith(tw) || tw.startsWith(lw)));
      if (!hint && lw.length >= 5) {
        let bestD = Math.max(1, Math.floor(lw.length / 4)) + 1;
        for (const tw of tWords) if (Math.abs(tw.length - lw.length) <= 2) { const dd = lev(lw, tw); if (dd < bestD) { bestD = dd; hint = tw; } }
      }
      unknown.push(hint ? `${w} (transcript: "${hint}")` : w);
    }
    if (unknown.length) warn(`names not in the transcript, check their spelling: ${unknown.join(', ')}`);
  }
}

// ── length ──
const total = buildTimeline(r).total;
if (total < 45 || total > 240) warn(`about ${Math.round(total)} s long at the estimated pace (aim for 60–180 s)`);

for (const w of warns) console.log(`WARN  ${w}`);
for (const f of fails) console.log(`FAIL  ${f}`);
console.log(fails.length ? `\n${fails.length} problem(s) in src/report-${name}.json: fix them before voicing.`
  : `OK  src/report-${name}.json: ${(r.segments || []).length} stories, ${allLines.length} lines, about ${Math.round(total)} s before voicing${
    shortSegs.length ? `; short: ${shortSegs.length} stories, ${shortLines.length} lines, about ${Math.round(buildTimeline(r, null, SHORT).total)} s` : ''}${warns.length ? `; ${warns.length} warning(s) to look at` : ''}.`);
process.exit(fails.length ? 1 : 0);
