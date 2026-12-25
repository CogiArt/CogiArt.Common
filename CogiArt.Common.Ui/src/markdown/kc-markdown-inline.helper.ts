// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the inline markers of an answer, line by line: **bold**, *italic*, ***bold italic***, `code`, [text](address) and
 * ![alt](address). Only the marker characters ever disappear, and only when they are clearly markers; in doubt they stay text.
 * Stars: outside there must be a word boundary, inside a word (or a quote, a sign, a symbol), so 5*3*2, 5 *3* 2, (a+b) *c* d, *.txt and
 * a path between double stars stay as they are; the closing marker is the next run of as many stars, else there is no pair. Backticks: single ones
 * with no letter or digit outside; what is between them is literal. A link or image shows its text and behind it the address in
 * round brackets, as plain text; an address looks like one (scheme, path, mail address or domain), has no white space, no [ and at most
 * MAX_ADDRESS_LENGTH characters, so list[0](5) is no link. No pair reaches over a line break. Every search stops at the next candidate or after a
 * bounded length, so the time grows with the length of the text only.
 */
import { KcMarkdownLinkMatch } from './kc-markdown-link-match.interface';
import { KcMarkdownRun } from './kc-markdown-run.interface';
import { KcMarkdownSpan } from './kc-markdown-span.interface';

type RunStyle = Omit<KcMarkdownRun, 'text'>;

const STAR = '*';
const BACKTICK = '`';
const OPEN_BRACKET = '[';
const CLOSE_BRACKET = ']';
const OPEN_PAREN = '(';
const CLOSE_PAREN = ')';
const BANG = '!';
const LINE_BREAK = '\n';
const LABEL_TO_ADDRESS = '](';
const MASK = 'x';
const ITALIC_STARS = 1;
const BOLD_STARS = 2;
const BOLD_ITALIC_STARS = 3;
const MAX_ADDRESS_LENGTH = 2048;
const PLAIN: RunStyle = { bold: false, italic: false, code: false };
const WHITE_SPACE = /\s/;
const WORD = /[\p{L}\p{N}]/u;
const LETTER = /\p{L}/u;
const ADDRESS = /^[/#?.]|^[a-z][a-z\d+.-]*:|@|\.\p{L}{2,}(?:[/?#:]|$)/iu;
const NO_LINK_AFTER = /[\p{L}\p{N}\])\\]/u;
const BEFORE_OPENING = /[\s(„‚"'\p{Pi}\p{Pf}–—]/u;
const INNER_START = /[\p{L}\p{N}\p{S}\p{Pi}\p{Pf}(„‚"'#@&§¿¡…_\-–—]/u;
const INNER_END_OF_PATH = /[\s/\\]/;
const AFTER_CLOSING = /[\s.,;:!?)\]}"'…\-–—\p{Pi}\p{Pf}]/u;
const JOINING = /[.,:;?]/;
const JOINED = /[\p{L}\p{N}*]/u;
const WORD_START = /^\p{L}{2}/u;
const FACTOR = /[\p{N})]/u;
const QUOTATION = /["']/;
const PATTERN_START = /[-_]/;
const PATTERN_REST = /^(?:-\S|[.,:;?][{[.?])/;

const matches = (pattern: RegExp, char: string | undefined): boolean => char !== undefined && pattern.test(char);

const pushRun = (runs: KcMarkdownRun[], text: string, style: RunStyle): void => {
  if (text === '') return;
  const last = runs.at(-1);
  if (last && last.bold === style.bold && last.italic === style.italic && last.code === style.code) {
    runs[runs.length - 1] = { ...last, text: last.text + text };
    return;
  }
  runs.push({ text, ...style });
};

const runLength = (text: string, from: number, char: string, to = text.length): number => {
  let end = from;
  while (end < to && text[end] === char) end++;
  return end - from;
};

const codeAt = (line: string, open: number): KcMarkdownSpan | null => {
  if (matches(WORD, line[open - 1])) return null;
  const close = line.indexOf(BACKTICK, open + 1);
  if (close < 0 || line[close + 1] === BACKTICK || matches(WORD, line[close + 1])) return null;
  return { end: close + 1, code: line.slice(open + 1, close), link: null };
};

const linkAt = (line: string, open: number): KcMarkdownLinkMatch | null => {
  let index = open + 1;
  while (index < line.length && line[index] !== CLOSE_BRACKET) {
    if (line[index] === OPEN_BRACKET) return null;
    index++;
  }
  if (index === open + 1 || !line.startsWith(LABEL_TO_ADDRESS, index)) return null;
  const label = line.slice(open + 1, index);
  const start = index + LABEL_TO_ADDRESS.length;
  let depth = 0;
  for (index = start; index < line.length && (line[index] !== CLOSE_PAREN || depth > 0); index++) {
    if (WHITE_SPACE.test(line[index]) || line[index] === OPEN_BRACKET || index - start > MAX_ADDRESS_LENGTH) return null;
    if (line[index] === OPEN_PAREN) depth++;
    if (line[index] === CLOSE_PAREN) depth--;
  }
  const address = line.slice(start, index);
  if (index >= line.length || !LETTER.test(address) || !ADDRESS.test(address)) return null;
  return { label, address, end: index + 1 };
};

const spansOf = (line: string, inLink: boolean): Map<number, KcMarkdownSpan> => {
  const spans = new Map<number, KcMarkdownSpan>();
  let index = 0;
  while (index < line.length) {
    const char = line[index];
    let span: KcMarkdownSpan | null = null;
    let step = 1;
    if (char === BACKTICK) {
      step = runLength(line, index, BACKTICK);
      if (step === 1) span = codeAt(line, index);
    } else if (!inLink && (char === OPEN_BRACKET || (char === BANG && line[index + 1] === OPEN_BRACKET)) && !matches(NO_LINK_AFTER, line[index - 1])) {
      const link = linkAt(line, char === BANG ? index + 1 : index);
      if (link) span = { end: link.end, code: null, link };
      else if (char === BANG) step = 2;
    }
    if (span) spans.set(index, span);
    index = span ? span.end : index + step;
  }
  return spans;
};

const maskOf = (line: string, spans: Map<number, KcMarkdownSpan>): string => {
  let mask = '';
  let from = 0;
  for (const [start, span] of spans) {
    mask += line.slice(from, start) + MASK.repeat(span.end - start);
    from = span.end;
  }
  return mask + line.slice(from);
};

const canOpen = (mask: string, open: number, stars: number): boolean => {
  const code = mask.codePointAt(open + stars);
  if (code === undefined) return false;
  const inner = String.fromCodePoint(code);
  if (!INNER_START.test(inner) || (open > 0 && !BEFORE_OPENING.test(mask[open - 1]))) return false;
  if (stars === ITALIC_STARS && (PATTERN_START.test(inner) || matches(QUOTATION, mask[open - 1]))) return false;
  if (WORD_START.test(mask.slice(open + stars, open + stars + 2))) return true;
  let before = open - 1;
  while (before >= 0 && WHITE_SPACE.test(mask[before])) before--;
  return !matches(FACTOR, mask[before]) && !(matches(LETTER, mask[before]) && !matches(LETTER, mask[before - 1]));
};

const canClose = (mask: string, close: number, stars: number): boolean => {
  if (INNER_END_OF_PATH.test(mask[close - 1])) return false;
  const after = mask[close + stars];
  if (after === undefined) return true;
  if (stars === ITALIC_STARS && PATTERN_REST.test(mask.slice(close + stars, close + stars + 2))) return false;
  return AFTER_CLOSING.test(after) && !(JOINING.test(after) && matches(JOINED, mask[close + stars + 1]));
};

const closingStars = (mask: string, from: number, to: number, stars: number): number => {
  let index = from;
  while (index < to) {
    const run = runLength(mask, index, STAR, to);
    if (run === stars) return canClose(mask, index, stars) ? index : -1;
    if (run >= BOLD_ITALIC_STARS) return -1;
    index += Math.max(run, 1);
  }
  return -1;
};

const readLine = (line: string, base: RunStyle, inLink: boolean, runs: KcMarkdownRun[]): void => {
  const spans = spansOf(line, inLink);
  const mask = maskOf(line, spans);
  const read = (from: number, to: number, style: RunStyle): void => {
    let plainFrom = from;
    let index = from;
    while (index < to) {
      const span = spans.get(index);
      if (span) {
        pushRun(runs, line.slice(plainFrom, index), style);
        if (span.link) {
          readLine(span.link.label, style, true, runs);
          pushRun(runs, ` (${span.link.address})`, style);
        } else {
          pushRun(runs, span.code ?? '', { ...style, code: true });
        }
        index = plainFrom = span.end;
        continue;
      }
      const stars = runLength(mask, index, STAR, to);
      if (stars >= ITALIC_STARS && stars <= BOLD_ITALIC_STARS && canOpen(mask, index, stars)) {
        const close = closingStars(mask, index + stars, to, stars);
        if (close > 0) {
          pushRun(runs, line.slice(plainFrom, index), style);
          read(index + stars, close, { ...style, bold: style.bold || stars >= BOLD_STARS, italic: style.italic || stars !== BOLD_STARS });
          index = plainFrom = close + stars;
          continue;
        }
      }
      index += Math.max(stars, 1);
    }
    pushRun(runs, line.slice(plainFrom, to), style);
  };
  read(0, line.length, base);
};

export const readKcMarkdownRuns = (text: string): KcMarkdownRun[] => {
  const runs: KcMarkdownRun[] = [];
  text.split(LINE_BREAK).forEach((line, index) => {
    if (index > 0) pushRun(runs, LINE_BREAK, PLAIN);
    readLine(line, PLAIN, false, runs);
  });
  return runs;
};
