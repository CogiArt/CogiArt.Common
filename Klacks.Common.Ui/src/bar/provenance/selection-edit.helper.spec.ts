// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { editFromSelection } from './selection-edit.helper';

describe('editFromSelection', () => {
  it('takes the range of a selection and the text inserted in its place', () => {
    expect(editFromSelection('abcd', 'aXd', { start: 1, end: 3 }, 'insertText')).toEqual({ start: 1, end: 3, inserted: 'X' });
  });

  it('places a deletion by its direction when nothing is selected, also between equal characters', () => {
    expect(editFromSelection('aa', 'a', { start: 1, end: 1 }, 'deleteContentBackward')).toEqual({ start: 0, end: 1, inserted: '' });
    expect(editFromSelection('aa', 'a', { start: 1, end: 1 }, 'deleteContentForward')).toEqual({ start: 1, end: 2, inserted: '' });
    expect(editFromSelection('ab word', 'ab ', { start: 7, end: 7 }, 'deleteWordBackward')).toEqual({ start: 3, end: 7, inserted: '' });
  });

  it('inserts at the caret', () => {
    expect(editFromSelection('aa', 'aaa', { start: 1, end: 1 }, 'insertText')).toEqual({ start: 1, end: 1, inserted: 'a' });
  });

  it('gives null for a deletion without a direction, an unknown selection or a value the selection does not explain', () => {
    expect(editFromSelection('aa', 'a', { start: 1, end: 1 }, 'deleteContent')).toBeNull();
    expect(editFromSelection('aa', 'ab', { start: null, end: null }, 'insertText')).toBeNull();
    expect(editFromSelection('abc', 'abXc', { start: 0, end: 0 }, 'insertText')).toBeNull();
    expect(editFromSelection('ab', 'a', { start: 5, end: 5 }, 'deleteContentBackward')).toBeNull();
  });
});
