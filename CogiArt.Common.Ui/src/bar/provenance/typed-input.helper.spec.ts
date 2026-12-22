// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CompositionState } from './composition-state.interface';
import { compositionValue, isTypedChange, isTypedInput, splitInsertion } from './typed-input.helper';

describe('typed input rules', () => {
  it.each([
    'insertText',
    'insertCompositionText',
    'insertFromComposition',
    'insertLineBreak',
    'insertParagraph',
    'deleteContentBackward',
    'deleteCompositionText',
    'deleteByComposition',
  ])('counts %s as typed', (inputType) => {
    expect(isTypedInput(inputType)).toBe(true);
  });

  it.each([
    'insertFromPaste',
    'insertFromDrop',
    'insertReplacementText',
    'insertFromYank',
    'insertFromPasteAsQuotation',
    'historyUndo',
    'historyRedo',
    '',
  ])('counts %s as not typed', (inputType) => {
    expect(isTypedInput(inputType)).toBe(false);
  });

  it.each([
    ['insertText', 'a', 'a', true],
    ['insertText', 'a', 'b', false],
    ['insertText', 'ab', 'a', false],
    ['insertText', null, 'a', false],
    ['insertText', null, '', false],
    ['insertLineBreak', null, '\n', true],
    ['insertLineBreak', null, '\n\n', false],
    ['insertLineBreak', null, 'x', false],
    ['insertParagraph', null, '\n', true],
    ['insertParagraph', null, '\nfoo', false],
    ['insertCompositionText', 'ka', '', true],
    ['insertCompositionText', 'ka', 'ka', true],
    ['insertCompositionText', 'ka', 'kb', false],
    ['insertCompositionText', null, 'ka', false],
    ['insertFromComposition', 'ka', 'ka', true],
    ['insertFromComposition', 'ka', '', true],
    ['insertFromComposition', 'ka', 'kb', false],
    ['deleteContentBackward', null, '', true],
    ['deleteContentBackward', null, 'x', false],
    ['deleteByCut', null, '', true],
    ['deleteByCut', null, 'x', false],
    ['insertFromPaste', 'x', 'x', false],
    ['insertFromPaste', null, '', false],
    ['historyUndo', null, '', false],
    ['unknownType', 'a', 'a', false],
    ['', null, '', false],
  ])('isTypedChange(%j, %j, %j) is %s', (inputType, data, inserted, expected) => {
    expect(isTypedChange(inputType as string, data as string | null, inserted as string)).toBe(expected);
  });

  it('joins the words around a composition with the composition text', () => {
    const composition: CompositionState = { before: 'Hello ', after: ' world' };

    expect(compositionValue(composition, 'big')).toBe('Hello big world');
    expect(compositionValue(composition, '')).toBe('Hello  world');
  });

  it('finds the inserted part between the unchanged start and end', () => {
    expect(splitInsertion('Hello world', 'Hello big world')).toEqual({ before: 'Hello ', inserted: 'big ', after: 'world' });
    expect(splitInsertion('', 'Autofilled')).toEqual({ before: '', inserted: 'Autofilled', after: '' });
    expect(splitInsertion('Hello', 'Hell')).toEqual({ before: 'Hell', inserted: '', after: '' });
  });

  it.each([
    ['insert at the start', 'world', 'Hello world', { before: '', inserted: 'Hello ', after: 'world' }],
    ['insert in the middle', 'ac', 'abc', { before: 'a', inserted: 'b', after: 'c' }],
    ['insert at the end', 'Hello', 'Hello!', { before: 'Hello', inserted: '!', after: '' }],
    ['replace', 'a cat sat', 'a dog sat', { before: 'a ', inserted: 'dog', after: ' sat' }],
    ['delete in the middle', 'abc', 'ac', { before: 'a', inserted: '', after: 'c' }],
    ['delete at the start', 'abc', 'bc', { before: '', inserted: '', after: 'bc' }],
    ['delete everything', 'abc', '', { before: '', inserted: '', after: '' }],
    ['no change', 'abc', 'abc', { before: 'abc', inserted: '', after: '' }],
  ])('splitInsertion: %s', (_name, previous, next, expected) => {
    expect(splitInsertion(previous as string, next as string)).toEqual(expected);
  });
});

describe('splitInsertion and surrogate pairs', () => {
  it.each([
    ['another character with the same high surrogate', 'a\u{1F600}', 'a\u{1F601}', { before: 'a', inserted: '\u{1F601}', after: '' }],
    ['a character before one with the same high surrogate', '\u{1F600}', '\u{1F601}\u{1F600}', { before: '', inserted: '\u{1F601}', after: '\u{1F600}' }],
    ['another character with the same low surrogate', '\u{1F600}b', '\u{1F200}b', { before: '', inserted: '\u{1F200}', after: 'b' }],
  ])('never cuts inside a character: %s', (_name, previous, next, expected) => {
    expect(splitInsertion(previous, next)).toEqual(expected);
  });
});
