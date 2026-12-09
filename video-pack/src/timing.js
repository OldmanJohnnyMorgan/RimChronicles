// Shared by the Remotion templates and the Node scripts (validate, make-audio), so subtitles,
// letters and music all agree on when each line shows.

export const QUADRUMS = ['Aprimay', 'Jugust', 'Septober', 'Decembary'];
const ORD = (n) => {
  const s = ['th', 'st', 'nd', 'rd'];
  const v = n % 100;
  return n + (s[(v - 20) % 10] || s[v] || s[0]);
};

// Days from 1st of Aprimay 5500 to the game's day 0. A game can start in any quadrum (and the year turns at
// Aprimay), so the export's own dates set it: see calibrateCalendar.
let calendarOffset = 0;

/** Days since 1st of Aprimay 5500 for a date as the game writes it ("10th of Septober, 5501"), or null. */
export const absoluteDay = (date) => {
  const m = /^(\d+)\w*\s+of\s+(\w+),\s*(\d+)$/.exec((date || '').trim());
  const q = m ? QUADRUMS.indexOf(m[2]) : -1;
  return q < 0 ? null : (Number(m[3]) - 5500) * 60 + q * 15 + Number(m[1]) - 1;
};

/** Lines the calendar up with the export: the header's founded (or exported) day and date. */
export const calibrateCalendar = (header) => {
  const when = [header?.founded, header?.exported, header?.ended].find((w) => w?.date && w.day != null && absoluteDay(w.date) != null);
  calendarOffset = when ? absoluteDay(when.date) - when.day : 0;
};

/** RimWorld calendar: 60-day years of four 15-day quadrums, from 1st of Aprimay 5500, offset to the game's start. */
export const dateOf = (gameDay) => {
  const day = gameDay + calendarOffset;
  return {
    year: 5500 + Math.floor(day / 60),
    quadrum: QUADRUMS[Math.floor((day % 60) / 15)],
    dayOfQuadrum: (day % 15) + 1,
    long: `${ORD((day % 15) + 1)} of ${QUADRUMS[Math.floor((day % 60) / 15)]}, ${5500 + Math.floor(day / 60)}`,
  };
};

// Reading pace. Narration is slower and calmer than the news read.
const PACE = { narrator: 0.36, news: 0.30 };
const LINE_PAD = { narrator: 0.7, news: 0.5 };
const GAP = 0.35;

export const words = (s) => s.trim().split(/\s+/).filter(Boolean).length;
export const lineSeconds = (text, voice) => LINE_PAD[voice] + words(text) * PACE[voice];

/** The bulletin template's lines: the full intro starts after the logo slam, the short one almost at once. */
export const NEWS_START = { full: 5.0, short: 1.2 };

/** Lines a shot speaks: [{ voice, text }]. Bulletins speak their own narration; the ending reads the epilogue. */
export const shotLines = (shot, data) => {
  const s = shot.slots;
  if (shot.template === 'news_bulletin') {
    const b = data.byId[s.bulletin];
    const intro = s.variant === 'full' ? [`This is ${data.reporter.outlet}. I'm ${data.reporter.name}.`] : [];
    return [...intro, ...b.narration].map((text) => ({ voice: 'news', text }));
  }
  if (shot.template === 'ending_card' && s.read_aloud) {
    return data.epilogueParagraphs().map((text) => ({ voice: 'narrator', text, paragraph: true }));
  }
  // The correspondent's field report: the manifest's lines, else her editorial, else what happened while she stayed.
  if (shot.template === 'field_report' && !(s.narration || []).length) {
    const r = data.byId[s.report] || {};
    const said = r.editorial ? [r.editorial] : (r.moments || []).slice(0, 2).map((m) => m.replace(/([^.!?])$/, '$1.'));
    return said.map((text) => ({ voice: 'news', text }));
  }
  // A fallen colony's last bulletin: the news desk loses contact.
  if (shot.template === 'last_bulletin' && !(s.narration || []).length) {
    return [{ voice: 'news', text: `We have lost contact with ${data.header.colony}.` }];
  }
  return (s.narration || []).map((text) => ({ voice: s.voice || 'narrator', text }));
};

/** A line's stable id: the voice plus an FNV-1a hash of its text, so a changed line gets a new id (and a new take). */
export const lineId = (voice, text) => {
  let h = 0x811c9dc5;
  const s = `${voice}\u0000${text}`;
  for (let i = 0; i < s.length; i++) {
    h ^= s.charCodeAt(i);
    h = Math.imul(h, 0x01000193) >>> 0;
  }
  return `${voice}-${h.toString(16).padStart(8, '0')}`;
};

/**
 * Who reads each role: the reporter's lines in the reporter's voice (chronicle `reporter.voice`, else male unless
 * the reporter's pronoun is "she"), the narrator's in the other one. So a male reporter gets a female narrator.
 */
export const speakers = (reporter = {}) => {
  const news = reporter.voice || (reporter.pronoun === 'she' ? 'female' : 'male');
  return { news, narrator: news === 'female' ? 'male' : 'female' };
};

/** Every distinct line the manifest speaks, for the voice tool: [{ id, voice, speaker, text }]. */
export const allLines = (manifest, data) => {
  const who = speakers(data.reporter);
  const seen = new Map();
  for (const shot of manifest.shots)
    for (const l of shotLines(shot, data)) {
      const id = lineId(l.voice, l.text);
      if (!seen.has(id)) seen.set(id, { id, voice: l.voice, speaker: who[l.voice], text: l.text });
    }
  return [...seen.values()];
};

// A recorded or cloned line plays for its real length plus this tail before the subtitle goes.
const AUDIO_TAIL = 0.2;

/**
 * Timed lines for a shot, in seconds from the shot's start. `voice` is public/voice/voice.json
 * ({ lines: { [id]: { file, seconds } } }): a line with audio takes its real length; the rest keep the estimate.
 */
export const timeShot = (shot, data, voice = null) => {
  const lines = shotLines(shot, data);
  let t = shot.template === 'news_bulletin' ? NEWS_START[shot.slots.variant || 'short']
    : shot.template === 'ending_card' ? 2.6 : 0.7;
  return lines.map((l) => {
    const id = lineId(l.voice, l.text);
    const audio = voice?.lines?.[id];
    const dur = audio?.seconds != null ? audio.seconds + AUDIO_TAIL : lineSeconds(l.text, l.voice) * (l.paragraph ? 0.92 : 1);
    const out = { ...l, id, start: t, end: t + dur, audio: audio?.file ?? null };
    t += dur + (l.paragraph ? 0.9 : GAP);
    return out;
  });
};

/**
 * Whole-video timeline: each shot's start and timed lines, in seconds. A manifest duration is a minimum: when a
 * shot's lines (recorded or estimated) need longer, the shot stretches to its last line plus a short tail, and the
 * entry's `shot` is a copy with the stretched `duration` (and `stretchedFrom`), so templates follow it.
 */
export const TAIL = 0.4;
export const timeline = (manifest, data, voice = null) => {
  let t = 0;
  return manifest.shots.map((shot, i) => {
    const timed = timeShot(shot, data, voice);
    const need = timed.length ? Math.ceil((timed[timed.length - 1].end + TAIL) * 10) / 10 : 0;
    const dur = Math.max(shot.duration, need);
    const eff = dur === shot.duration ? shot : { ...shot, duration: dur, stretchedFrom: shot.duration };
    const lines = timed.map((l) => ({ ...l, absStart: t + l.start, absEnd: t + l.end }));
    const out = { index: i, shot: eff, start: t, end: t + dur, lines };
    t += dur;
    return out;
  });
};

/** The video's length: the manifest's durations, or with `data` (and the voice) the stretched timeline's. */
export const totalSeconds = (manifest, data = null, voice = null) =>
  data ? timeline(manifest, data, voice).at(-1).end : manifest.shots.reduce((a, s) => a + s.duration, 0);
