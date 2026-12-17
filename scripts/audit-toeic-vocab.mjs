import fs from "node:fs";
import path from "node:path";

const root = path.resolve(import.meta.dirname, "..");
const input = path.join(root, "wwwroot", "sample-data", "toeic.vi.json");
const output = path.join(root, "reports", "toeic-vocab-audit.md");
const data = JSON.parse(fs.readFileSync(input, "utf8"));
const issues = [];
const allowedPos = new Set(["v", "n", "adj", "adv", "prep", "phr", "phr v", "idiom", "adj/n", "n/v", "v/adj", "v/n", "v/prep"]);
// ponytail: common non-ly adverbs; extend when the audit flags a legitimate one
const flatAdverbs = new Set(["fast", "hard", "late", "long", "straight", "well", "far", "soon", "often", "again", "almost", "already", "also", "always", "never", "ever", "still", "just", "only", "even", "too", "very", "quite", "thus", "hence", "yet", "now", "then", "here", "there", "abroad", "ahead", "aloud", "apart", "aside", "overseas", "downward", "upward", "forward", "backward", "onward", "afterward", "afterwards", "likewise", "otherwise", "meanwhile", "outdoors", "indoors", "overnight", "downtown", "upstream", "downstream", "offline", "online", "onsite", "firsthand", "headfirst", "sideways", "halfway", "closer", "tight", "wide", "high", "deep", "low", "early", "daily", "weekly", "monthly", "yearly", "north", "south", "east", "west", "nonetheless", "further", "together", "away", "back", "home", "outside", "inside", "upstairs", "downstairs", "twice", "thrice", "twofold", "live", "solo", "fulltime", "parttime", "onscreen", "offscreen", "onstage", "backstage", "onboard", "ashore", "underground", "overhead", "underfoot", "inward", "outward", "skyward", "seaward", "landward"]);

function add(severity, rule, category, word, detail) {
  issues.push({ severity, rule, category, word, detail });
}

function normalized(value) {
  return String(value ?? "").toLowerCase().replace(/[^a-z]/g, "");
}

function related(a, b) {
  a = normalized(a);
  b = normalized(b);
  if (!a || !b) return false;
  if (a === b || a.includes(b) || b.includes(a)) return true;
  const ceiling = Math.min(a.length, b.length, 6);
  let common = 0;
  while (common < ceiling && a[common] === b[common]) common++;
  return common >= 4;
}

for (const category of data.vocabCategories) {
  for (const item of category.items) {
    const where = category.id;
    const word = item.en;
    const family = item.wordFamily ?? {};

    if (!allowedPos.has(item.pos)) add("error", "unknown-pos", where, word, `POS: ${item.pos}`);
    if (!/^\/(?!\/).+\/$/.test(item.ipa)) add("error", "invalid-ipa-shape", where, word, item.ipa);
    if (/[\p{Script=Han}\p{Script=Cyrillic}]/u.test(item.vi)) add("error", "foreign-script-in-vi", where, word, item.vi);
    if (!/^(?:['"(]*[A-Z]|\d)/.test(item.example)) add("warning", "example-capitalization", where, word, item.example);
    if (!/[.!?]$/.test(item.example)) add("warning", "example-ending", where, word, item.example);
    if (item.collocation.split(/\s+/).length < 2) add("review", "single-word-collocation", where, word, item.collocation);
    if (!related(word, item.collocation) && !related(word, item.example)) {
      add("review", "word-not-visible-in-usage", where, word, `${item.collocation} | ${item.example}`);
    }

    const expectedSlot = ({ v: "v", n: "n", adj: "adj", adv: "adv" })[item.pos];
    if (expectedSlot && !family[expectedSlot]) {
      add("warning", "missing-pos-family-slot", where, word, `Expected wordFamily.${expectedSlot}`);
    } else if (expectedSlot && !related(word, family[expectedSlot])) {
      add("review", "family-headword-mismatch", where, word, `wordFamily.${expectedSlot}: ${family[expectedSlot]}`);
    }

    for (const [slot, value] of Object.entries(family)) {
      if (!value) continue;
      if (/\b(null|undefined|n\/a)\b/i.test(value)) {
        add("error", "family-placeholder", where, word, `${slot}: ${value}`);
      }
      for (const member of value.split(",").map(x => normalized(x)).filter(Boolean)) {
        // ponytail: suffix heuristics only; allowlists are intentionally small, so hits are candidates, not confirmed errors
        if (slot === "adv" && !/ly$|wise$|wards?$|ways?$|style$|time$|site$|house$/.test(member) && !flatAdverbs.has(member)) {
          add("review", "adv-slot-not-adverb-like", where, word, `${member}`);
        }
        if (slot === "v" && /ness$|ship$|ism$|ist$|ity$|hood$/.test(member)) add("review", "verb-slot-noun-like", where, word, `${member}`);
        if (slot === "adj" && /ness$|ship$|ism$|ist$|ity$|hood$|ment$|tion$|sion$|ance$|ence$/.test(member)) add("review", "adj-slot-noun-like", where, word, `${member}`);
      }
    }

    const latinInVi = item.vi.match(/\b[A-Za-z]{4,}\b/g) ?? [];
    const englishTokens = new Set([...word.split(/\s+/), ...Object.values(family).flatMap(v => (v ?? "").split(/[\s,]+/))].map(normalized).filter(t => t.length >= 4));
    const leaked = latinInVi.filter(w => englishTokens.has(normalized(w)));
    if (leaked.length) add("review", "english-leaked-into-vi", where, word, leaked.join(", "));
    if (item.example.length < 20) add("review", "example-too-short", where, word, item.example);
  }
}

const rank = { error: 0, warning: 1, review: 2 };
issues.sort((a, b) => rank[a.severity] - rank[b.severity] || a.category.localeCompare(b.category) || a.word.localeCompare(b.word));
const counts = Object.fromEntries(["error", "warning", "review"].map(x => [x, issues.filter(i => i.severity === x).length]));
const words = data.vocabCategories.flatMap(c => c.items);
const rows = issues.map(i => `| ${i.severity} | ${i.rule} | ${i.category} | ${i.word} | ${String(i.detail).replaceAll("|", "\\|")} |`).join("\n");
const report = `# TOEIC vocabulary audit\n\nGenerated: ${new Date().toISOString()}\n\n- Categories: ${data.vocabCategories.length}\n- Words: ${words.length}\n- Errors: ${counts.error}\n- Warnings: ${counts.warning}\n- Manual review candidates: ${counts.review}\n\n> Heuristic audit only. Review candidates are not confirmed errors.\n\n| Severity | Rule | Category | Word | Detail |\n|---|---|---|---|---|\n${rows || "| - | - | - | - | No issues |"}\n`;

fs.mkdirSync(path.dirname(output), { recursive: true });
fs.writeFileSync(output, report, "utf8");
console.log(`Audited ${words.length} words: ${counts.error} errors, ${counts.warning} warnings, ${counts.review} review candidates.`);
console.log(path.relative(root, output));
process.exitCode = counts.error ? 1 : 0;
