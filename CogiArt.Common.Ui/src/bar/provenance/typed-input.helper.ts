// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The typed-input rules of the bar: which input types count as typed, whether one change of the field is really typed text,
 * the field value during a composition, and the part a change inserted. The kind comes from the input event only, never from the text.
 * @param inputType - The input type of an input event
 * @param data - The text the input event reports as inserted, or null
 * @param inserted - The part of the input's text that the change inserted
 * @param previous - The input's text before the change
 * @param next - The input's text after the change
 * @param composition - The person's words before and after the composition, as they were at compositionstart
 * @param compositionText - The whole composition text an input event reports so far
 */
import { CompositionState } from './composition-state.interface';
import { TextInsertion } from './text-insertion.interface';
import { splitsCharacter } from './splits-character.helper';
import {
  COMPOSITION_INPUT_TYPES,
  INSERT_TEXT_INPUT_TYPE,
  LINE_BREAK,
  LINE_BREAK_INPUT_TYPES,
  TYPED_DELETE_PREFIX,
  TYPED_INPUT_TYPES,
} from './typed-input.constants';

export function isTypedInput(inputType: string): boolean {
  return TYPED_INPUT_TYPES.has(inputType) || inputType.startsWith(TYPED_DELETE_PREFIX);
}

export function isTypedChange(inputType: string, data: string | null, inserted: string): boolean {
  if (inputType === INSERT_TEXT_INPUT_TYPE) {
    return data !== null && inserted === data;
  }

  if (LINE_BREAK_INPUT_TYPES.has(inputType)) {
    return inserted === LINE_BREAK;
  }

  if (COMPOSITION_INPUT_TYPES.has(inputType)) {
    return inserted.length === 0 || inserted === data;
  }

  return inputType.startsWith(TYPED_DELETE_PREFIX) && inserted.length === 0;
}

export function compositionValue(composition: CompositionState, compositionText: string): string {
  return composition.before + compositionText + composition.after;
}

export function splitInsertion(previous: string, next: string): TextInsertion {
  let start = 0;
  while (start < previous.length && start < next.length && previous[start] === next[start]) {
    start++;
  }
  if (splitsCharacter(previous, start) || splitsCharacter(next, start)) {
    start--;
  }

  let end = 0;
  while (end < previous.length - start && end < next.length - start && previous[previous.length - 1 - end] === next[next.length - 1 - end]) {
    end++;
  }
  if (end > 0 && (splitsCharacter(previous, previous.length - end) || splitsCharacter(next, next.length - end))) {
    end--;
  }

  return { before: next.slice(0, start), inserted: next.slice(start, next.length - end), after: next.slice(next.length - end) };
}
