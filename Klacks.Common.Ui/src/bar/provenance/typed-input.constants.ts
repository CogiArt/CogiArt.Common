// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input types and strings that decide whether a change of a text field was typed by the person: the plain typing types,
 * the delete prefix, the insert, line-break and composition groups, and the line break itself.
 */
export const TYPED_INPUT_TYPES: ReadonlySet<string> = new Set([
  'insertText',
  'insertCompositionText',
  'insertFromComposition',
  'insertLineBreak',
  'insertParagraph',
]);
export const TYPED_DELETE_PREFIX = 'delete';
export const INSERT_TEXT_INPUT_TYPE = 'insertText';
export const LINE_BREAK_INPUT_TYPES: ReadonlySet<string> = new Set(['insertLineBreak', 'insertParagraph']);
export const COMPOSITION_INPUT_TYPES: ReadonlySet<string> = new Set(['insertCompositionText', 'insertFromComposition']);
export const COMPOSITION_EVENT_INPUT_TYPES: ReadonlySet<string> = new Set([
  'insertCompositionText',
  'insertFromComposition',
  'deleteCompositionText',
  'deleteByComposition',
]);
export const BACKWARD_SUFFIX = 'Backward';
export const FORWARD_SUFFIX = 'Forward';
export const LINE_BREAK = '\n';
