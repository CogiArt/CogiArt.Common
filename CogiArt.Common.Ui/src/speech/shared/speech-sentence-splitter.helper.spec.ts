// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechOutput } from './speech-output.constants';
import { splitSentences } from './speech-sentence-splitter.helper';

const MAX = SpeechOutput.MAX_SENTENCE_CHARS;
const PREFIXES = ['NAME', 'MAIL', 'TEL', 'URL', 'IBAN', 'AHV', 'REF'] as const;

describe('splitSentences', () => {
  it('holds a short piece back until a sentence end with white space after it has the minimum length', () => {
    expect(splitSentences('Hallo Welt.', false)).toEqual({ sentences: [], rest: 'Hallo Welt.' });
    expect(splitSentences('Hallo Welt. Das ist gut. Und', false)).toEqual({ sentences: ['Hallo Welt. Das ist gut. '], rest: 'Und' });
  });

  it('with app token prefixes never cuts a token prefix from the digits that follow it', () => {
    const lead = 'Bitte schreibe heute noch an ';
    expect(splitSentences(`${lead}NAME\n0001 und frage nach. Dann`, false, PREFIXES)).toEqual({
      sentences: [`${lead}NAME\n0001 und frage nach. `],
      rest: 'Dann',
    });
    expect(splitSentences(`${lead}NAME. 0001 und frage nach. Dann`, false, PREFIXES)).toEqual({
      sentences: [`${lead}NAME. 0001 und frage nach. `],
      rest: 'Dann',
    });
    expect(splitSentences(`${lead}name.\n0001 und frage nach. Dann`, false, PREFIXES).sentences).toEqual([`${lead}name.\n0001 und frage nach. `]);
    expect(splitSentences(`${lead}IBAN.. 0001 und frage nach. Dann`, false, PREFIXES).sentences).toEqual([`${lead}IBAN.. 0001 und frage nach. `]);
  });

  it('with app token prefixes waits for the next text when a token prefix ends the buffer, and cuts when no digits follow', () => {
    const lead = 'Bitte schreibe heute noch an ';
    expect(splitSentences(`${lead}NAME\n`, false, PREFIXES)).toEqual({ sentences: [], rest: `${lead}NAME\n` });
    expect(splitSentences(`${lead}NAME. `, false, PREFIXES)).toEqual({ sentences: [], rest: `${lead}NAME. ` });
    expect(splitSentences(`${lead}NAME\n`, true, PREFIXES)).toEqual({ sentences: [`${lead}NAME\n`], rest: '' });
    expect(splitSentences(`${lead}NAME\nDann geht es weiter`, false, PREFIXES)).toEqual({
      sentences: [`${lead}NAME\n`],
      rest: 'Dann geht es weiter',
    });
    expect(splitSentences(`${lead}Mail. Dann`, false, PREFIXES).sentences).toEqual([`${lead}Mail. `]);
  });

  it('with app token prefixes gives the same pieces for a split token when the text arrives in chunks', () => {
    const whole = 'Bitte schreibe heute noch an NAME\n0001 und frage nach. Dann';
    let buffer = '';
    const got: string[] = [];
    for (const chunk of ['Bitte schreibe heute noch an NAME', '\n', '00', '01 und frage nach. ', 'Dann']) {
      buffer += chunk;
      const split = splitSentences(buffer, false, PREFIXES);
      got.push(...split.sentences);
      buffer = split.rest;
    }
    expect(got).toEqual(['Bitte schreibe heute noch an NAME\n0001 und frage nach. ']);
    expect(buffer).toBe('Dann');
    expect(splitSentences(whole, false, PREFIXES).sentences).toEqual(got);
  });

  it('splitter_without_prefixes_cuts_after_a_word_that_looks_like_a_prefix', () => {
    expect(splitSentences('Die Telefonnummer lautet NAME. 0001 folgt jetzt hier.', true)).toEqual({
      sentences: ['Die Telefonnummer lautet NAME. ', '0001 folgt jetzt hier.'],
      rest: '',
    });
    expect(splitSentences('Die Telefonnummer lautet NAME. 0001 folgt jetzt hier.', true, PREFIXES).sentences).toEqual([
      'Die Telefonnummer lautet NAME. 0001 folgt jetzt hier.',
    ]);
  });

  it('keeps an abbreviation below the minimum joined with its sentence', () => {
    expect(splitSentences('Dr. Meier kommt morgen um acht Uhr. Dann', false)).toEqual({
      sentences: ['Dr. Meier kommt morgen um acht Uhr. '],
      rest: 'Dann',
    });
  });

  it('gives the same pieces when the text arrives in chunks', () => {
    const whole = 'Das ist der erste Satz. Das ist der zweite Satz! Und ein dritter Satz? Rest';
    const expected = splitSentences(whole, false);
    let buffer = '';
    const got: string[] = [];
    for (const chunk of ['Das ist der er', 'ste Satz', '. Das ist der zweite Sa', 'tz! Und ein dritter Satz', '? Rest']) {
      buffer += chunk;
      const split = splitSentences(buffer, false);
      got.push(...split.sentences);
      buffer = split.rest;
    }
    expect(got).toEqual(expected.sentences);
    expect(buffer).toBe(expected.rest);
  });

  describe('the sign of a line whose number comes later', () => {
    it.each(['-', '*', '>'])('stays in one piece with the number: %s', (sign) => {
      const line = `${sign} Rückerstattung inkl. MwSt. 500 CHF`;

      expect(splitSentences(line, true)).toEqual({ sentences: [line], rest: '' });
      expect(splitSentences(`Die Abrechnung:\n${line}\nDanke`, true).sentences.find((piece) => piece.includes('MwSt.'))).toContain('500 CHF');
    });

    it('does not take a number in the address of a link for the number of the line', () => {
      const line = '- [Rückerstattung](https://example.com/a2) inkl. MwSt. 500 CHF';

      expect(splitSentences(line, true).sentences).toEqual([line]);
    });

    it('waits for the end of the line while the text still arrives', () => {
      const whole = '- Rückerstattung inkl. MwSt. 500 CHF und mehr. Dann kommt noch ein Satz.\nEnde';
      let buffer = '';
      const got: string[] = [];
      for (const char of whole) {
        const split = splitSentences(buffer + char, false);
        got.push(...split.sentences);
        buffer = split.rest;
      }

      expect(got).toEqual(splitSentences(whole, false).sentences);
      expect(got[0]).toBe('- Rückerstattung inkl. MwSt. 500 CHF und mehr. ');
    });

    it('changes nothing for a line without a number, a number already spoken or a line without a sign', () => {
      expect(splitSentences('- Das ist ein ganzer Satz. Und noch einer.\n5 Stück', true).sentences[0]).toBe('- Das ist ein ganzer Satz. ');
      expect(splitSentences('- Das sind 3 ganze Sätze hier. Und noch 5.', true).sentences[0]).toBe('- Das sind 3 ganze Sätze hier. ');
      expect(splitSentences('Rückerstattung inkl. MwSt. 500 CHF', true).sentences[0]).toBe('Rückerstattung inkl. MwSt. ');
    });

    it('still keeps the limit of a piece', () => {
      const split = splitSentences(`- ${'Ein ganz kurzer Satz. '.repeat(40)}500 CHF`, true);

      expect(split.sentences[0]).toBe('- Ein ganz kurzer Satz. Ein ganz kurzer Satz. ');
      expect(split.sentences.every((piece) => piece.length <= MAX)).toBe(true);
    });
  });

  it('does not end a sentence at a dot inside a number or without white space after it', () => {
    expect(splitSentences('Der Wert ist 3.5 Prozent und mehr als das.Ende', false)).toEqual({
      sentences: [],
      rest: 'Der Wert ist 3.5 Prozent und mehr als das.Ende',
    });
  });

  it('ends a piece at a line break, at an ellipsis and after a closing quote', () => {
    expect(splitSentences('Eine Zeile mit genug Zeichen\nZweite', false)).toEqual({ sentences: ['Eine Zeile mit genug Zeichen\n'], rest: 'Zweite' });
    expect(splitSentences('Das dauert wirklich sehr lange… Dann', false).sentences).toEqual(['Das dauert wirklich sehr lange… ']);
    expect(splitSentences('Er sagte: "Das ist ein langer Satz." Danach', false).sentences).toEqual(['Er sagte: "Das ist ein langer Satz." ']);
  });

  it('cuts a piece without a sentence end at the last space before the limit', () => {
    const words = Array.from({ length: 120 }, () => 'wort').join(' ');
    const split = splitSentences(words, false);

    expect(split.sentences).toHaveLength(1);
    expect(split.sentences[0].length).toBeLessThanOrEqual(MAX);
    expect(split.sentences[0].endsWith(' ')).toBe(true);
    expect(split.sentences[0] + split.rest).toBe(words);
  });

  it('cuts at the limit when there is no space, and never inside a surrogate pair', () => {
    const plain = splitSentences('x'.repeat(MAX + 10), false);
    expect(plain.sentences).toEqual(['x'.repeat(MAX)]);
    const emoji = splitSentences('x'.repeat(MAX - 1) + '\u{1F600}'.repeat(5), false);
    expect(emoji.sentences[0]).toBe('x'.repeat(MAX - 1));
    expect(emoji.sentences[0] + emoji.rest).toBe('x'.repeat(MAX - 1) + '\u{1F600}'.repeat(5));
  });

  it('flushes the rest as a piece when the answer is final, and drops white space only', () => {
    expect(splitSentences('Kurz', true)).toEqual({ sentences: ['Kurz'], rest: '' });
    expect(splitSentences('Das ist ein ganzer Satz hier.   ', true)).toEqual({ sentences: ['Das ist ein ganzer Satz hier.   '], rest: '' });
    expect(splitSentences('  \n ', true)).toEqual({ sentences: [], rest: '' });
    expect(splitSentences('', true)).toEqual({ sentences: [], rest: '' });
  });

  it('is contiguous for any input: the pieces and the rest give the buffer back, and no piece is too long', () => {
    const alphabet = ['- ', '\n- ', '5', 'a', 'b', ' ', '. ', '!', '?', '\n', '…', '\u{1F600}', 'wort ', 'Dr. '];
    let seed = 7;
    const next = (): number => {
      seed = (seed * 1103515245 + 12345) % 2147483648;
      return seed;
    };
    for (let round = 0; round < 200; round++) {
      let text = '';
      const parts = (next() % 400) + 1;
      for (let index = 0; index < parts; index++) text += alphabet[next() % alphabet.length];
      const split = splitSentences(text, false);
      expect(split.sentences.join('') + split.rest).toBe(text);
      for (const sentence of split.sentences) expect(sentence.length).toBeLessThanOrEqual(MAX + 8);
    }
  });
});
