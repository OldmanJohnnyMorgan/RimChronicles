// For Rim Chronicles News: checks a received package before it's used. Every consent must be true, on a consent
// version RCN knows, with a credit name and a reply address; the story must check clean too.
//   node scripts/check-submission.mjs <package folder or unzipped folder>
import { existsSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';

const KNOWN_CONSENT = [1];
const folder = resolve(process.argv[2] || '.');
const problems = [];
const file = resolve(folder, 'submission.json');
if (!existsSync(file)) {
  console.log(`FAIL  ${folder} has no submission.json`);
  process.exit(1);
}
const s = JSON.parse(readFileSync(file, 'utf8'));
const c = s.consent || {};
if (s.submission_version !== 1) problems.push(`submission_version ${s.submission_version} (expected 1)`);
if (!KNOWN_CONSENT.includes(c.consent_version)) problems.push(`consent_version ${c.consent_version} isn't one RCN knows`);
for (const k of ['agree_terms', 'age_ok', 'own_game']) if (c[k] !== true) problems.push(`consent.${k} is not true`);
if (!s.credit?.name?.trim()) problems.push('no credit name');
if (!/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(s.reply_to || '')) problems.push('no valid reply_to email');
for (const f of ['chronicle-export.json', 'manifest.json']) if (!existsSync(resolve(folder, f))) problems.push(`missing ${f}`);

if (problems.length) {
  for (const p of problems) console.log(`FAIL  ${p}`);
  console.log('\nDon\'t use this package: reply and ask for a complete submission.');
  process.exit(1);
}
const h = JSON.parse(readFileSync(resolve(folder, 'chronicle-export.json'), 'utf8')).header;
console.log(`OK  ${h.colony}: ${h.card_title}${h.dev ? ' (dev)' : ''}. Credit: ${s.credit.name}${s.credit.channel ? ` (${s.credit.channel})` : ''}. Reply to ${s.reply_to}.`);
if (s.notes) console.log(`    Notes: ${s.notes}`);
