// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the product rename: fails when a file outside rename/keep.json still contains an old product word or a retired name,
 * or when rename/keep.json is malformed.
 * All names come from the repo files written by rename.ps1 (rename-stamp.json, legacy-names.json) and the copies placed by the tool
 * (frozen.json, concept-words.json); no product name is written into this spec.
 * Scanned files: git ls-files (tracked plus untracked, not ignored); skipped: rename/**, binary (NUL in the first 8 KB), files over 5 MB, lock files, build folders.
 * Keep semantics follow the rename tool: paths (glob, / separators, ** any depth) keep whole files; paths + lineRegex keep matching lines;
 * paths + tokenRegex mask matching spans; without paths the regex applies to all files.
 * @param REPO_ROOT - Folder containing .git, found by walking up from this spec
 * @param RENAME_FOLDER - Folder rename/ at the repo root that holds stamp, legacy word list, keep list, frozen strings and concept words
 */
import { execFileSync } from 'child_process';
import { closeSync, existsSync, openSync, readFileSync, readSync, statSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

type StampFile = Readonly<{ family?: string; slots?: Record<string, string>; identifiers?: Record<string, string>; identifierPrefix?: string; legacyWords?: string[]; retired?: string[] }>;
type LegacyNamesFile = Readonly<{ slots?: Record<string, string[]>; identifiers?: Record<string, string[]>; family?: string[] }>;
type KeepFileEntry = Readonly<{ id?: string; reason?: string; paths?: string[]; lineRegex?: string; tokenRegex?: string }>;
type KeepFile = Readonly<{ keep?: KeepFileEntry[] }>;
type ConceptEntry = Readonly<{ word?: string; identifiers?: string[]; identifierPatterns?: string[]; phrases?: string[]; linePatterns?: string[] }>;
type ConceptRules = Readonly<{ identifiers: Set<string>; identifierPatterns: RegExp[]; phrases: string[]; linePatterns: RegExp[] }>;
type Rule = Readonly<{ token: string; pattern: RegExp; word: string | null; checkIdentifier: boolean }>;
type KeepEntry = Readonly<{ id: string; reason: string; paths: RegExp[]; lineRegex: RegExp | null; tokenRegex: RegExp | null }>;
type KeepSet = Readonly<{ entries: KeepEntry[]; problems: string[] }>;

const RENAME_FOLDER = 'rename';
const STAMP_FILE = 'rename-stamp.json';
const LEGACY_NAMES_FILE = 'legacy-names.json';
const KEEP_FILE = 'keep.json';
const FROZEN_FILE = 'frozen.json';
const CONCEPT_WORDS_FILE = 'concept-words.json';
const BINARY_PROBE_BYTES = 8192;
const MAX_FILE_BYTES = 5 * 1024 * 1024;
const MAX_REPORTED_LINES = 100;
const MAX_LINE_EXCERPT = 140;
const SCAN_TIMEOUT_MS = 180000;
const SKIPPED_FOLDERS = ['.git', 'node_modules', 'bin', 'obj', 'dist', 'target', '.angular'];
const SKIPPED_FILE_NAMES = ['package-lock.json', 'pnpm-lock.yaml', 'cargo.lock'];
const EMPTY_CONCEPT: ConceptRules = { identifiers: new Set<string>(), identifierPatterns: [], phrases: [], linePatterns: [] };

const findRepoRoot = (): string => {
  let directory = dirname(fileURLToPath(import.meta.url));
  for (;;) {
    if (existsSync(join(directory, '.git'))) return directory;
    const parent = dirname(directory);
    if (parent === directory) throw new Error('No .git folder or file found above ' + dirname(fileURLToPath(import.meta.url)));
    directory = parent;
  }
};

const REPO_ROOT = findRepoRoot();

const escapeRegExp = (value: string): string => value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

const readJson = <T>(name: string): T | null => {
  const path = join(REPO_ROOT, RENAME_FOLDER, name);
  return existsSync(path) ? (JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, '')) as T) : null;
};

const globToRegExp = (glob: string): RegExp => {
  let source = '^';
  for (let index = 0; index < glob.length; index++) {
    const character = glob[index];
    if (character === '*') {
      if (glob[index + 1] === '*') {
        index++;
        if (glob[index + 1] === '/') {
          index++;
          source += '(?:.*/)?';
        } else {
          source += '.*';
        }
      } else {
        source += '[^/]*';
      }
    } else if (character === '?') {
      source += '[^/]';
    } else {
      source += escapeRegExp(character);
    }
  }
  return new RegExp(source + '$');
};

const appliesTo = (entry: KeepEntry, path: string): boolean => entry.paths.length === 0 || entry.paths.some((regex) => regex.test(path));

const loadKeep = (): KeepSet => {
  const entries: KeepEntry[] = [];
  const problems: string[] = [];
  const file = readJson<KeepFile>(KEEP_FILE);
  if (file === null) {
    problems.push('rename/keep.json is missing (copy templates/keep.json.example and review it once per repo)');
    return { entries, problems };
  }
  if (!Array.isArray(file.keep)) {
    problems.push("property 'keep' (array) is missing");
    return { entries, problems };
  }
  const ids = new Set<string>();
  const compile = (pattern: string | undefined, label: string): RegExp | null => {
    if (pattern === undefined) return null;
    try {
      return new RegExp(pattern);
    } catch (error) {
      problems.push(`${label} does not compile: ${(error as Error).message}`);
      return null;
    }
  };
  file.keep.forEach((item, position) => {
    const id = typeof item.id === 'string' ? item.id : '';
    const label = id.trim() === '' ? `entry #${position + 1}` : `entry '${id}'`;
    if (id.trim() === '') problems.push(`${label}: id is missing or empty`);
    else if (ids.has(id)) problems.push(`${label}: duplicate id`);
    else ids.add(id);
    const reason = typeof item.reason === 'string' ? item.reason : '';
    if (reason.trim() === '') problems.push(`${label}: reason is missing or empty`);
    const paths = Array.isArray(item.paths) ? item.paths : [];
    if (paths.length === 0 && item.lineRegex === undefined && item.tokenRegex === undefined) {
      problems.push(`${label}: needs at least one of paths, lineRegex, tokenRegex`);
    }
    entries.push({
      id,
      reason,
      paths: paths.map(globToRegExp),
      lineRegex: compile(item.lineRegex, `${label}: lineRegex`),
      tokenRegex: compile(item.tokenRegex, `${label}: tokenRegex`),
    });
  });
  return { entries, problems };
};

const isWholeFileKept = (keep: KeepSet, path: string): boolean =>
  keep.entries.some((entry) => entry.paths.length > 0 && entry.lineRegex === null && entry.tokenRegex === null && appliesTo(entry, path));

const lineRegexesFor = (keep: KeepSet, path: string): RegExp[] =>
  keep.entries.filter((entry) => entry.lineRegex !== null && appliesTo(entry, path)).map((entry) => entry.lineRegex as RegExp);

const tokenRegexesFor = (keep: KeepSet, path: string): RegExp[] =>
  keep.entries.filter((entry) => entry.tokenRegex !== null && appliesTo(entry, path)).map((entry) => entry.tokenRegex as RegExp);

const buildRules = (stamp: StampFile, legacy: LegacyNamesFile | null): Rule[] => {
  const currentWords = new Set<string>(Object.values(stamp.slots ?? {}));
  const slotWords = new Set<string>(stamp.legacyWords ?? []);
  Object.values(legacy?.slots ?? {}).forEach((words) => words.forEach((word) => slotWords.add(word)));
  const families = new Set<string>(legacy?.family ?? []);
  if (stamp.family !== undefined) families.delete(stamp.family);

  const rules: Rule[] = [];
  const bareWords = [...slotWords].filter((word) => !currentWords.has(word)).sort();
  for (const word of bareWords) {
    const lower = word.toLowerCase();
    const upper = word.toUpperCase();
    const escaped = escapeRegExp(lower);
    rules.push({ token: word, pattern: new RegExp(escapeRegExp(word) + '(?![a-z])', 'g'), word, checkIdentifier: true });
    rules.push({ token: upper, pattern: new RegExp('(?<![A-Z])' + escapeRegExp(upper) + '(?![A-Z])', 'g'), word, checkIdentifier: false });
    const pathLike =
      `(?<![A-Za-z0-9])${escaped}(?=[-_])|(?<=[-_/\\\\.@])${escaped}(?![A-Za-z0-9])|(?<![A-Za-z0-9])${escaped}(?=\\.[A-Za-z])`;
    const quoted = `(?<=")${escaped}(?=")|(?<=')${escaped}(?=')|(?<=\`)${escaped}(?=\`)`;
    rules.push({ token: lower, pattern: new RegExp(`${pathLike}|${quoted}`, 'g'), word, checkIdentifier: false });
    const lowerCamel = word.charAt(0).toLowerCase() + word.slice(1);
    rules.push({ token: lowerCamel, pattern: new RegExp('(?<![A-Za-z0-9])' + escapeRegExp(lowerCamel) + '(?=[A-Z])', 'g'), word, checkIdentifier: true });
  }

  const compoundWords = [...new Set([...slotWords, ...currentWords])].sort();
  for (const family of [...families].sort()) {
    const familyCamel = family.charAt(0).toLowerCase() + family.slice(1);
    for (const word of compoundWords) {
      const camelForm = familyCamel + word;
      rules.push({ token: camelForm, pattern: new RegExp('(?<![A-Za-z0-9])' + escapeRegExp(camelForm) + '(?![a-z])', 'g'), word: null, checkIdentifier: false });
      const forms = [
        `${family}.${word}`,
        `${family}${word}`,
        `${family} ${word}`,
        `${family.toLowerCase()}-${word.toLowerCase()}`,
        `${family.toLowerCase()}_${word.toLowerCase()}`,
        `${family.toUpperCase()}_${word.toUpperCase()}`,
        `${family.toLowerCase()}.${word.toLowerCase()}`,
        `@${family.toLowerCase()}/${word.toLowerCase()}`,
      ];
      for (const form of forms) {
        const isUpperOnly = /[A-Z]/.test(form) && !/[a-z]/.test(form);
        rules.push({ token: form, pattern: new RegExp(escapeRegExp(form) + (isUpperOnly ? '(?![A-Z])' : '(?![a-z])'), 'g'), word: null, checkIdentifier: false });
      }
    }
  }

  const vendorIds = new Set<string>();
  if (stamp.identifierPrefix) {
    for (const word of new Set([...slotWords, ...currentWords])) vendorIds.add(`${stamp.identifierPrefix}.${word.toLowerCase()}`);
  }
  Object.values(legacy?.identifiers ?? {}).forEach((ids) => ids.forEach((id) => vendorIds.add(id)));
  Object.values(stamp.identifiers ?? {}).forEach((id) => vendorIds.delete(id));
  for (const id of [...vendorIds].sort()) {
    rules.push({ token: id, pattern: new RegExp('(?<![A-Za-z0-9_.-])' + escapeRegExp(id) + '(?![A-Za-z0-9_-])', 'g'), word: null, checkIdentifier: false });
  }

  for (const retired of stamp.retired ?? []) {
    for (const form of new Set([retired, retired.toLowerCase(), retired.toUpperCase()])) {
      const retiredPattern = form === retired ? escapeRegExp(form) + '(?![a-z])' : '(?<![A-Za-z])' + escapeRegExp(form) + '(?![A-Za-z])';
      rules.push({ token: form, pattern: new RegExp(retiredPattern, 'g'), word: null, checkIdentifier: false });
    }
  }
  return rules;
};

const conceptFor = (entries: ConceptEntry[], word: string): ConceptRules => {
  const matching = entries.filter((entry) => (entry.word ?? '').toLowerCase() === word.toLowerCase());
  if (matching.length === 0) return EMPTY_CONCEPT;
  return {
    identifiers: new Set(matching.flatMap((entry) => entry.identifiers ?? [])),
    identifierPatterns: matching.flatMap((entry) => (entry.identifierPatterns ?? []).map((pattern) => new RegExp(pattern))),
    phrases: matching.flatMap((entry) => entry.phrases ?? []),
    linePatterns: matching.flatMap((entry) => (entry.linePatterns ?? []).map((pattern) => new RegExp(pattern))),
  };
};

const matchesConcept = (concept: ConceptRules, identifier: string): boolean =>
  concept.identifiers.has(identifier) || concept.identifierPatterns.some((regex) => regex.test(identifier));

const isAllowedIdentifier = (concept: ConceptRules, identifier: string): boolean =>
  matchesConcept(concept, identifier) ||
  (identifier.length > 0 && identifier.charAt(0) !== identifier.charAt(0).toUpperCase() && matchesConcept(concept, identifier.charAt(0).toUpperCase() + identifier.slice(1)));

const listRepoFiles = (): string[] => {
  const output = execFileSync('git', ['-c', 'core.quotepath=off', 'ls-files', '-z', '--cached', '--others', '--exclude-standard'], {
    cwd: REPO_ROOT,
    encoding: 'utf8',
    maxBuffer: 256 * 1024 * 1024,
  });
  return [...new Set(output.split('\0').filter((path) => path !== '').map((path) => path.split('\\').join('/')))];
};

const isBinary = (path: string): boolean => {
  const descriptor = openSync(path, 'r');
  try {
    const buffer = Buffer.alloc(BINARY_PROBE_BYTES);
    const read = readSync(descriptor, buffer, 0, buffer.length, 0);
    return buffer.subarray(0, read).includes(0);
  } finally {
    closeSync(descriptor);
  }
};

const listScannedFiles = (): string[] =>
  listRepoFiles().filter((relative) => {
    const segments = relative.split('/');
    const name = segments[segments.length - 1].toLowerCase();
    if (relative.startsWith(RENAME_FOLDER + '/')) return false;
    if (segments.some((segment) => SKIPPED_FOLDERS.includes(segment.toLowerCase()))) return false;
    if (SKIPPED_FILE_NAMES.includes(name) || name.endsWith('.lock')) return false;
    const full = join(REPO_ROOT, relative);
    if (!existsSync(full) || !statSync(full).isFile()) return false;
    return statSync(full).size <= MAX_FILE_BYTES && !isBinary(full);
  });

const maskLiterals = (line: string, literals: string[]): string => {
  const characters = line.split('');
  for (const literal of literals.filter((value) => value.length > 0)) {
    let start = line.indexOf(literal);
    while (start >= 0) {
      for (let index = start; index < start + literal.length; index++) characters[index] = ' ';
      start = line.indexOf(literal, start + literal.length);
    }
  }
  return characters.join('');
};

const maskRegexes = (line: string, regexes: RegExp[]): string => {
  const characters = line.split('');
  for (const regex of regexes) {
    for (const match of line.matchAll(new RegExp(regex.source, regex.flags.includes('g') ? regex.flags : regex.flags + 'g'))) {
      if (match[0].length === 0) continue;
      const start = match.index ?? 0;
      for (let index = start; index < start + match[0].length; index++) characters[index] = ' ';
    }
  }
  return characters.join('');
};

const isIdentifierCharacter = (character: string): boolean => /[A-Za-z0-9_]/.test(character);

const enclosingIdentifier = (line: string, index: number, length: number): string => {
  let start = index;
  while (start > 0 && isIdentifierCharacter(line[start - 1])) start--;
  let end = index + length;
  while (end < line.length && isIdentifierCharacter(line[end])) end++;
  return line.substring(start, end);
};

const describeHit = (path: string, line: number, token: string, text: string): string => {
  const trimmed = text.trim();
  const excerpt = trimmed.length > MAX_LINE_EXCERPT ? trimmed.substring(0, MAX_LINE_EXCERPT) + '...' : trimmed;
  return `${path}:${line}  [${token}]  ${excerpt}`;
};

const withMore = (entries: string[]): string[] =>
  entries.length > MAX_REPORTED_LINES ? [...entries.slice(0, MAX_REPORTED_LINES), `... and ${entries.length - MAX_REPORTED_LINES} more`] : entries;

const frozenStrings = (): string[] => readJson<{ frozen?: string[] }>(FROZEN_FILE)?.frozen ?? [];
const conceptEntries = (): ConceptEntry[] => readJson<{ entries?: ConceptEntry[] }>(CONCEPT_WORDS_FILE)?.entries ?? [];

describe('rename residue guard', () => {
  it('has no file outside keep.json containing an old product word or a retired name', () => {
    const keep = loadKeep();
    expect(keep.problems, 'rename/keep.json is invalid, see the keep.json test').toEqual([]);
    const stamp = readJson<StampFile>(STAMP_FILE);
    expect(
      stamp,
      'rename/rename-stamp.json is missing. Run: pwsh -File scripts/rename/rename.ps1 -Mode stamp -Repo <this repo> -Slot <slots>',
    ).not.toBeNull();

    const rules = buildRules(stamp as StampFile, readJson<LegacyNamesFile>(LEGACY_NAMES_FILE));
    const frozen = frozenStrings();
    const concept = conceptEntries();
    const prefilter = new RegExp([...new Set(rules.map((rule) => escapeRegExp(rule.token.toLowerCase())))].join('|'));
    const offenders: string[] = [];

    for (const relative of listScannedFiles()) {
      if (isWholeFileKept(keep, relative)) continue;
      const lineKeeps = lineRegexesFor(keep, relative);
      const tokenKeeps = tokenRegexesFor(keep, relative);
      const lines = readFileSync(join(REPO_ROOT, relative), 'utf8').split('\n');
      lines.forEach((rawLine, index) => {
        const line = rawLine.replace(/\r$/, '');
        if (!prefilter.test(line.toLowerCase())) return;
        if (lineKeeps.some((regex) => regex.test(line))) return;
        const masked = maskRegexes(maskLiterals(line, frozen), tokenKeeps);
        for (const rule of rules) {
          const allowlist = rule.word === null ? EMPTY_CONCEPT : conceptFor(concept, rule.word);
          if (allowlist.linePatterns.some((regex) => regex.test(line))) continue;
          const scan = maskLiterals(masked, allowlist.phrases);
          for (const match of scan.matchAll(rule.pattern)) {
            const start = match.index ?? 0;
            if (rule.checkIdentifier && isAllowedIdentifier(allowlist, enclosingIdentifier(line, start, match[0].length))) continue;
            offenders.push(describeHit(relative, index + 1, match[0], line));
          }
        }
      });
    }

    expect(
      withMore([...new Set(offenders)]),
      'Old product words or retired names found outside rename/keep.json. Run the rename tool (apply) or, for a deliberate exception, add a reviewed entry to rename/keep.json (or concept-words.json for a professional word).',
    ).toEqual([]);
  }, SCAN_TIMEOUT_MS);

  it('keeps keep.json valid (unique id, non-empty reason, paths or lineRegex or tokenRegex)', () => {
    expect(loadKeep().problems).toEqual([]);
  });
});
