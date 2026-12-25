// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the small Markdown subset of an assistant answer into blocks of plain text runs, so the page can show it without ever
 * treating a character as markup. It never changes the content: only clear markers disappear, in doubt a line stays as written.
 * Blocks: paragraphs (cut at blank lines; line breaks and indentation stay in the text), headings (# to ###### and a space; a
 * single # before a digit or a pipe is text), bulleted lists (- or * and a space; + is never a bullet; an item with a digit or a
 * currency sign anywhere shows its - or * as written instead of a bullet, since it may be a minus; before a pipe or a further - or
 * * the line is text), numbered lists (digits, . or ) and a space; every item keeps
 * its marker as written), rules (exactly --- or ***), code blocks between fences of three or more backticks (an open fence runs to
 * the end, so a streamed block is code at once; the text after the opening fence is kept as the language). Quote markers (>) stay
 * text. An item without text stays an item. Indented items of the same kind are flattened into their list (a nested list of the
 * other kind starts a block of its own), an indented line without marker continues the last item, a blank line between two items
 * of the same list keeps the list. Tables: a header row with pipes followed by a delimiter row (---, with : for the alignment) of
 * as many columns, at most MAX_COLUMNS; until the delimiter row is there the lines are a paragraph. Every following line with a
 * pipe that starts no other block is a body row; missing cells are empty, surplus cells are kept, \| is a pipe inside a cell.
 * Inline markers: see kc-markdown-inline.helper. Nothing in an answer can become a link or load anything, HTML stays literal text.
 * @param text - The answer as the model wrote it, possibly still streaming
 */
import { KcMarkdownBlock } from './kc-markdown-block.interface';
import { KcMarkdownBlockKind } from './kc-markdown-block-kind.type';
import { readKcMarkdownRuns } from './kc-markdown-inline.helper';
import { KcMarkdownOpenBlock } from './kc-markdown-open-block.interface';
import { KcMarkdownTable } from './kc-markdown-table.interface';
import { readKcMarkdownDelimiterRow, splitKcMarkdownRow } from './kc-markdown-table-row.helper';

const FIRST_NUMBER = 1;
const LINE_BREAK = '\n';
const PLAIN = { bold: false, italic: false, code: false };
const CARRIAGE_RETURN = /\r\n?/g;
const OPENING_FENCE = /^\s*(`{3,})([^`]*)$/;
const CLOSING_FENCE = /^\s*(`{3,})\s*$/;
const HORIZONTAL_RULE = /^\s*(?:---|\*\*\*)\s*$/;
const HEADING = /^\s{0,3}(?:#(?!\s+[\d|])|#{2,6})\s+(\S.*)$/s;
const BULLET = /^\s*([-*])\s+(\S.*)?$/s;
const NUMBERED = /^\s*(\d{1,9}[.)])\s+(\S.*)?$/s;
const NO_BULLET_ITEM = /^(?:\||[-*](?:\s|$))/;
const NUMBER_OR_CURRENCY = /[\p{N}\p{Sc}]/u;
const INDENTED = /^\s+\S/;

const bulletOf = (line: string): { item: string; sign: string } | null => {
  const bullet = line.match(BULLET);
  const item = bullet?.[2] ?? '';
  return bullet && !NO_BULLET_ITEM.test(item) ? { item, sign: bullet[1] } : null;
};

const markersOf = (open: KcMarkdownOpenBlock): readonly string[] | undefined => {
  if (open.kind !== 'bullets') return open.markers;
  const signs = open.items.map((item, index) => (NUMBER_OR_CURRENCY.test(item) ? (open.markers?.[index] ?? '') : ''));
  return signs.some((sign) => sign !== '') ? signs : undefined;
};

const toBlock = (open: KcMarkdownOpenBlock): KcMarkdownBlock | null => {
  if (open.kind === 'code') {
    const block: KcMarkdownBlock = { kind: 'code', items: [[{ text: open.items[0], ...PLAIN, code: true }]], start: FIRST_NUMBER };
    return open.language ? { ...block, language: open.language } : block;
  }
  if (open.kind === 'rule') return { kind: 'rule', items: [[{ text: open.items[0], ...PLAIN }]], start: FIRST_NUMBER };
  if (open.kind === 'paragraph' && open.items[0] === '') return null;
  const block: KcMarkdownBlock = { kind: open.kind, items: open.items.map((item) => readKcMarkdownRuns(item.trimEnd())), start: open.start };
  const markers = markersOf(open);
  return markers ? { ...block, markers } : block;
};

class BlockReader {
  readonly blocks: KcMarkdownBlock[] = [];
  private open: KcMarkdownOpenBlock | null = null;
  private afterBlank = false;
  private codeLines: string[] | null = null;
  private fence = '';
  private language = '';
  private lastParagraphLine = '';
  private tableHeader: string[] | null = null;
  private table: KcMarkdownTable | null = null;
  private rows: KcMarkdownTable['rows'][number][] = [];

  read(line: string): void {
    if (this.codeLines) {
      if ((line.match(CLOSING_FENCE)?.[1].length ?? 0) >= this.fence.length) this.closeCode();
      else this.codeLines.push(line);
      return;
    }
    if (this.table) {
      if (this.addRow(line)) return;
      this.close();
    }
    const fence = line.match(OPENING_FENCE);
    if (fence) {
      this.close();
      this.fence = fence[1];
      this.language = fence[2].trim();
      this.codeLines = [];
      return;
    }
    if (line.trim() === '') {
      this.tableHeader = null;
      if (!this.inList()) this.close();
      this.afterBlank = true;
      return;
    }
    this.readContent(line);
    this.afterBlank = false;
  }

  finish(): KcMarkdownBlock[] {
    if (this.codeLines) this.closeCode();
    this.close();
    return this.blocks;
  }

  private readContent(line: string): void {
    if (this.openTable(line)) return;
    this.tableHeader = null;
    if (HORIZONTAL_RULE.test(line)) {
      this.close();
      this.pushBlock({ kind: 'rule', items: [line.trim()], start: FIRST_NUMBER });
      return;
    }
    const bullet = bulletOf(line);
    if (bullet) {
      this.addItem('bullets', bullet.item, bullet.sign, FIRST_NUMBER);
      return;
    }
    const numbered = line.match(NUMBERED);
    if (numbered) {
      this.addItem('numbers', numbered[2] ?? '', numbered[1], parseInt(numbered[1], 10));
      return;
    }
    const list = this.inList() ? this.open : null;
    if (list && !this.afterBlank && INDENTED.test(line)) {
      list.items[list.items.length - 1] += LINE_BREAK + line.trim();
      return;
    }
    if (list) this.close();
    const heading = line.match(HEADING);
    if (heading) {
      this.close();
      this.pushBlock({ kind: 'heading', items: [heading[1]], start: FIRST_NUMBER });
      return;
    }
    const content = line.trimEnd();
    this.tableHeader = splitKcMarkdownRow(content);
    if (this.open?.kind === 'paragraph') {
      this.lastParagraphLine = content;
      this.open.items[0] += LINE_BREAK + content;
      return;
    }
    this.close();
    this.lastParagraphLine = content;
    this.open = { kind: 'paragraph', items: [content], start: FIRST_NUMBER };
  }

  private openTable(line: string): boolean {
    const header = this.tableHeader;
    if (!header || this.open?.kind !== 'paragraph') return false;
    const aligns = readKcMarkdownDelimiterRow(line);
    if (!aligns || aligns.length !== header.length) return false;
    const before = this.open.items[0];
    this.open.items[0] = before.slice(0, Math.max(0, before.length - this.lastParagraphLine.length - LINE_BREAK.length));
    this.close();
    this.tableHeader = null;
    this.table = { aligns, header: header.map(readKcMarkdownRuns), rows: [] };
    return true;
  }

  private addRow(line: string): boolean {
    const bullet = bulletOf(line);
    if ((bullet && !NUMBER_OR_CURRENCY.test(bullet.item)) || [OPENING_FENCE, NUMBERED, HEADING].some((other) => other.test(line))) return false;
    const cells = splitKcMarkdownRow(line);
    if (!cells) return false;
    const missing = Math.max(0, this.table!.header.length - cells.length);
    this.rows.push([...cells.map(readKcMarkdownRuns), ...Array.from({ length: missing }, () => [])]);
    return true;
  }

  private addItem(kind: KcMarkdownBlockKind, item: string, marker: string, start: number): void {
    if (this.open?.kind === kind) {
      this.open.items.push(item);
      this.open.markers?.push(marker);
      return;
    }
    this.close();
    this.open = { kind, items: [item], start, markers: [marker] };
  }

  private inList(): boolean {
    return this.open?.kind === 'bullets' || this.open?.kind === 'numbers';
  }

  private closeCode(): void {
    this.pushBlock({ kind: 'code', items: [(this.codeLines ?? []).join(LINE_BREAK)], start: FIRST_NUMBER, language: this.language });
    this.codeLines = null;
  }

  private close(): void {
    if (this.table) {
      this.blocks.push({ kind: 'table', items: [], start: FIRST_NUMBER, table: { ...this.table, rows: this.rows } });
      this.table = null;
      this.rows = [];
    }
    if (this.open) this.pushBlock(this.open);
    this.open = null;
  }

  private pushBlock(open: KcMarkdownOpenBlock): void {
    const block = toBlock(open);
    if (block) this.blocks.push(block);
  }
}

export function parseKcMarkdown(text: string): KcMarkdownBlock[] {
  const reader = new BlockReader();
  for (const line of text.replace(CARRIAGE_RETURN, LINE_BREAK).split(LINE_BREAK)) reader.read(line);
  return reader.finish();
}
