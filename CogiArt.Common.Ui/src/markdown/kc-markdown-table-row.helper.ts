// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads single lines of a Markdown table: the cells of a row and the alignments of a delimiter row. A pipe after a backslash is
 * part of its cell, the pipes at the start and the end of a row are optional. A delimiter cell has a colon or at least
 * three hyphens, since a single hyphen may stand for an empty value. A table has at most MAX_COLUMNS columns, so that padding
 * short rows cannot make the output grow out of proportion to the text.
 */
import { KcMarkdownColumnAlign } from './kc-markdown-column-align.type';

export const MAX_COLUMNS = 32;

const PIPE = '|';
const ESCAPE = '\\';
const COLON = ':';
const DELIMITER_CELL = /^(?::-+:?|-+:|-{3,})$/;

export const splitKcMarkdownRow = (line: string): string[] | null => {
  const row = line.trim();
  const cells: string[] = [];
  let cell = '';
  let pipes = 0;
  let endsWithPipe = false;
  for (let index = 0; index < row.length; index++) {
    endsWithPipe = false;
    if (row[index] === ESCAPE && row[index + 1] === PIPE) {
      cell += PIPE;
      index++;
    } else if (row[index] === PIPE) {
      cells.push(cell.trim());
      cell = '';
      pipes++;
      endsWithPipe = true;
    } else {
      cell += row[index];
    }
  }
  if (pipes === 0) return null;
  if (!endsWithPipe) cells.push(cell.trim());
  if (row.startsWith(PIPE)) cells.shift();
  return cells;
};

const alignOf = (cell: string): KcMarkdownColumnAlign => {
  if (!cell.endsWith(COLON)) return 'start';
  return cell.startsWith(COLON) ? 'center' : 'end';
};

export const readKcMarkdownDelimiterRow = (line: string): KcMarkdownColumnAlign[] | null => {
  const cells = splitKcMarkdownRow(line);
  if (!cells || cells.length === 0 || cells.length > MAX_COLUMNS) return null;
  return cells.every((cell) => DELIMITER_CELL.test(cell)) ? cells.map(alignOf) : null;
};
