// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Works out which range of the text a typed input event replaced from the selection the field had before the event, so equal neighbouring
 * characters cannot move the range. Returns null when the selection does not explain the new value.
 * @param previous - The text before the change
 * @param next - The field value after the change
 * @param selection - The selection the field had in the beforeinput event
 * @param inputType - The input type of the event; a deletion without a selection is explained only by its direction
 */
import { CapturedSelection } from './captured-selection.interface';
import { TextEdit } from './text-edit.interface';
import { BACKWARD_SUFFIX, FORWARD_SUFFIX } from './typed-input.constants';

export function editFromSelection(previous: string, next: string, selection: CapturedSelection, inputType: string): TextEdit | null {
  if (selection.start === null || selection.end === null) {
    return null;
  }

  const first = Math.min(selection.start, selection.end);
  const second = Math.max(selection.start, selection.end);
  if (second > previous.length) {
    return null;
  }

  const range = rangeOf(first, second, next.length - previous.length, inputType);
  if (range === null || range.start < 0 || range.end > previous.length) {
    return null;
  }

  const insertedLength = next.length - (previous.length - (range.end - range.start));
  if (insertedLength < 0) {
    return null;
  }

  const inserted = next.slice(range.start, range.start + insertedLength);
  const rebuilt = previous.slice(0, range.start) + inserted + previous.slice(range.end);
  return rebuilt === next ? { start: range.start, end: range.end, inserted } : null;
}

function rangeOf(first: number, second: number, delta: number, inputType: string): { start: number; end: number } | null {
  if (first < second || delta >= 0) {
    return { start: first, end: second };
  }

  if (inputType.endsWith(BACKWARD_SUFFIX)) {
    return { start: first + delta, end: first };
  }

  return inputType.endsWith(FORWARD_SUFFIX) ? { start: first, end: first - delta } : null;
}
