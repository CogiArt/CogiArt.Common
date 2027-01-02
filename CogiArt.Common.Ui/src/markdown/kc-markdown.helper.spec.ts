// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcMarkdownBlock } from './kc-markdown-block.interface';
import { KcMarkdownRun } from './kc-markdown-run.interface';
import { parseKcMarkdown } from './kc-markdown.helper';
import { MAX_COLUMNS } from './kc-markdown-table-row.helper';

const plain = (text: string): KcMarkdownRun => ({ text, bold: false, italic: false, code: false });
const bold = (text: string): KcMarkdownRun => ({ text, bold: true, italic: false, code: false });
const italic = (text: string): KcMarkdownRun => ({ text, bold: false, italic: true, code: false });
const code = (text: string): KcMarkdownRun => ({ text, bold: false, italic: false, code: true });
const paragraph = (...runs: KcMarkdownRun[]): KcMarkdownBlock => ({ kind: 'paragraph', items: [runs], start: 1 });
const textOf = (blocks: readonly KcMarkdownBlock[]): string =>
  blocks.map((block) => block.items.map((item) => item.map((run) => run.text).join('')).join('|')).join('/');

const MEASURED_ROUNDS = 30;
const FEWEST_ROUNDS = 3;
const LONGEST_MEASUREMENT_MS = 3000;
// Four times the text takes about four times the time when the scan is linear and 16 times when it is quadratic.
const LINEAR_WHEN_FOURFOLD = 8;

/**
 * How many times longer the second work takes, so the result does not depend on how fast the machine is. The fastest of many alternating
 * rounds counts: it leaves out the pauses of a busy machine and the first rounds, which run before the code is compiled. That works only with
 * short work, a few milliseconds at most; longer work is interrupted in every round when many processes run at once. Work that became very
 * slow gets fewer rounds, so the test fails soon.
 */
const timesLonger = (base: () => void, other: () => void): number => {
  const timeOf = (work: () => void): number => {
    const started = performance.now();
    work();
    return performance.now() - started;
  };
  const started = performance.now();
  let fastestBase = Infinity;
  let fastestOther = Infinity;
  for (let round = 0; round < MEASURED_ROUNDS; round++) {
    if (round >= FEWEST_ROUNDS && performance.now() - started > LONGEST_MEASUREMENT_MS) break;
    fastestBase = Math.min(fastestBase, timeOf(base));
    fastestOther = Math.min(fastestOther, timeOf(other));
  }
  return fastestOther / fastestBase;
};

const growthWhenFourfold = (build: (repeats: number) => string, repeats: number): number => {
  const single = build(repeats);
  const fourfold = build(4 * repeats);
  return timesLonger(
    () => parseKcMarkdown(single),
    () => parseKcMarkdown(fourfold),
  );
};

describe('parseKcMarkdown', () => {
  it('gives no block for an empty or blank text', () => {
    expect(parseKcMarkdown('')).toEqual([]);
    expect(parseKcMarkdown(' \n\n ')).toEqual([]);
  });

  it('keeps a text without markers as one plain paragraph', () => {
    expect(parseKcMarkdown('You have 12 notes.')).toEqual([paragraph(plain('You have 12 notes.'))]);
  });

  it('cuts paragraphs at blank lines and keeps a single line break inside a paragraph', () => {
    expect(parseKcMarkdown('One\ntwo\n\n\nThree\r\n\r\nFour')).toEqual([paragraph(plain('One\ntwo')), paragraph(plain('Three')), paragraph(plain('Four'))]);
  });

  it('shows bold, italic and inline code without their markers', () => {
    expect(parseKcMarkdown('**The app makes** notes, *short* ones with `code`.')).toEqual([
      paragraph(bold('The app makes'), plain(' notes, '), italic('short'), plain(' ones with '), code('code'), plain('.')),
    ]);
  });

  it('nests bold inside italic and keeps markers inside code literal', () => {
    expect(parseKcMarkdown('*aa **b** c*')).toEqual([
      paragraph(italic('aa '), { text: 'b', bold: true, italic: true, code: false }, italic(' c')),
    ]);
    expect(parseKcMarkdown('`**x**`')).toEqual([paragraph(code('**x**'))]);
  });

  it('shows bold italic between three stars', () => {
    expect(parseKcMarkdown('aa ***b c*** d')).toEqual([paragraph(plain('aa '), { text: 'b c', bold: true, italic: true, code: false }, plain(' d'))]);
  });

  it('keeps unclosed and empty markers as text', () => {
    expect(parseKcMarkdown('**Die App macht')).toEqual([paragraph(plain('**Die App macht'))]);
    expect(parseKcMarkdown('a ** b')).toEqual([paragraph(plain('a ** b'))]);
    expect(parseKcMarkdown('2 * 3 * 4')).toEqual([paragraph(plain('2 * 3 * 4'))]);
    expect(parseKcMarkdown('a ****')).toEqual([paragraph(plain('a ****'))]);
    expect(parseKcMarkdown('`open')).toEqual([paragraph(plain('`open'))]);
    expect(parseKcMarkdown('snake_case_name and __x__')).toEqual([paragraph(plain('snake_case_name and __x__'))]);
  });

  it('does not carry bold over a blank line', () => {
    expect(parseKcMarkdown('**a\n\nb**')).toEqual([paragraph(plain('**a')), paragraph(plain('b**'))]);
  });

  it('makes a bulleted list of lines starting with - or *, never with +, also without a blank line before it', () => {
    expect(parseKcMarkdown('Your notes:\n- **Anna** wrote\n* Ben called\n+ Carla')).toEqual([
      paragraph(plain('Your notes:')),
      { kind: 'bullets', items: [[bold('Anna'), plain(' wrote')], [plain('Ben called')]], start: 1 },
      paragraph(plain('+ Carla')),
    ]);
  });

  it('makes a numbered list in which every item keeps its number as written', () => {
    expect(parseKcMarkdown('3. three\n4) four\n9. nine')).toEqual([
      { kind: 'numbers', items: [[plain('three')], [plain('four')], [plain('nine')]], start: 3, markers: ['3.', '4)', '9.'] },
    ]);
  });

  it('flattens indented sub-items into the list and joins an indented continuation line to its item', () => {
    expect(parseKcMarkdown('- a\n  - b\n  more of b\n- c')).toEqual([
      { kind: 'bullets', items: [[plain('a')], [plain('b\nmore of b')], [plain('c')]], start: 1 },
    ]);
  });

  it('gives a nested list of the other kind a block of its own and keeps the numbering', () => {
    expect(parseKcMarkdown('1. a\n   - b\n2. c')).toEqual([
      { kind: 'numbers', items: [[plain('a')]], start: 1, markers: ['1.'] },
      { kind: 'bullets', items: [[plain('b')]], start: 1 },
      { kind: 'numbers', items: [[plain('c')]], start: 2, markers: ['2.'] },
    ]);
  });

  it('ends a list at a line without marker and at a change of list kind', () => {
    expect(parseKcMarkdown('- a\nAfter\n1. one\n- b')).toEqual([
      { kind: 'bullets', items: [[plain('a')]], start: 1 },
      paragraph(plain('After')),
      { kind: 'numbers', items: [[plain('one')]], start: 1, markers: ['1.'] },
      { kind: 'bullets', items: [[plain('b')]], start: 1 },
    ]);
  });

  it('shows a heading as a block of its own without the hashes', () => {
    expect(parseKcMarkdown('## Today\nText')).toEqual([{ kind: 'heading', items: [[plain('Today')]], start: 1 }, paragraph(plain('Text'))]);
    expect(parseKcMarkdown('#hashtag')).toEqual([paragraph(plain('#hashtag'))]);
  });

  it('keeps a code block literal, also while its fence is still open', () => {
    expect(parseKcMarkdown('```js\nconst a = **1**;\n<b>x</b>\n```\nAfter')).toEqual([
      { kind: 'code', items: [[code('const a = **1**;\n<b>x</b>')]], start: 1, language: 'js' },
      paragraph(plain('After')),
    ]);
    expect(parseKcMarkdown('```\nhalf')).toEqual([{ kind: 'code', items: [[code('half')]], start: 1 }]);
  });

  it('keeps horizontal rules as blocks and quote markers as text', () => {
    expect(parseKcMarkdown('a\n---\n> quoted\n***')).toEqual([
      paragraph(plain('a')),
      { kind: 'rule', items: [[plain('---')]], start: 1 },
      paragraph(plain('> quoted')),
      { kind: 'rule', items: [[plain('***')]], start: 1 },
    ]);
  });

  it('shows the address of a link or image as plain text behind its text', () => {
    expect(parseKcMarkdown('See [the **guide**](javascript:alert(1)) and ![logo](https://x.test/a.png).')).toEqual([
      paragraph(plain('See the '), bold('guide'), plain(' (javascript:alert(1)) and logo (https://x.test/a.png).')),
    ]);
    expect(parseKcMarkdown('[a](b c) [x] [](y)')).toEqual([paragraph(plain('[a](b c) [x] [](y)'))]);
    expect(parseKcMarkdown('[a](/b(c)) and [d](/e(f)')).toEqual([paragraph(plain('a (/b(c)) and [d](/e(f)'))]);
  });

  it('keeps HTML as literal text', () => {
    const html = '<script>alert(1)</script><img src=x onerror=alert(2)><a href="javascript:x">y</a>';
    expect(parseKcMarkdown(html)).toEqual([paragraph(plain(html))]);
    expect(parseKcMarkdown('**<img src=x onerror=alert(1)>**')).toEqual([paragraph(bold('<img src=x onerror=alert(1)>'))]);
  });

  it('never loses or adds a character of a chunk of a streamed answer except the markers', () => {
    const answer = '**Die App macht** Notizen.\n\n- *eins*\n- `zwei`\n1. drei';
    for (let length = 0; length <= answer.length; length++) {
      expect(() => parseKcMarkdown(answer.slice(0, length))).not.toThrow();
    }
    expect(textOf(parseKcMarkdown('**Die App ma'))).toBe('**Die App ma');
    expect(textOf(parseKcMarkdown(answer))).toBe('Die App macht Notizen./eins|zwei/drei');
  });

  it('parses a long text of unclosed markers and unclosed link addresses in time', () => {
    const noisy = (repeats: number): string => '*a [c **d (x) '.repeat(repeats) + '`';
    const addresses = (repeats: number): string => '[a](x'.repeat(repeats);
    const cases: readonly (readonly [(repeats: number) => string, number])[] = [
      [noisy, 600],
      [addresses, 3000],
      [(repeats) => '[a](('.repeat(repeats), 2500],
      [(repeats) => '*3 **a ***b `c`d '.repeat(repeats), 400],
      [(repeats) => '**ab *cd '.repeat(repeats), 800],
      [(repeats) => `+${' '.repeat(repeats)}5 *${' '.repeat(repeats)}*3`, 7000],
    ];
    for (const [build, repeats] of cases) {
      const fourfold = build(4 * repeats);
      expect(textOf(parseKcMarkdown(fourfold))).toBe(fourfold.trim());
      expect(growthWhenFourfold(build, repeats)).toBeLessThan(LINEAR_WHEN_FOURFOLD);
    }
  }, 120000);

  it('takes no longer for 64 KB of link starts than for the same text in small pieces', () => {
    const pieces = 128;
    for (const start of ['[a](', '[a]((((']) {
      const piece = start.repeat(Math.floor(512 / start.length));
      const whole = piece.repeat(pieces);
      const inPieces = (): void => {
        for (let count = 0; count < pieces; count++) parseKcMarkdown(piece);
      };
      expect(timesLonger(inPieces, () => parseKcMarkdown(whole))).toBeLessThan(3);
    }
  }, 60000);

  it('shows the sign of an item with a digit or a currency sign anywhere, and a bullet for the others of the same list', () => {
    expect(parseKcMarkdown('- Miete\n- Skonto 20\n* €\n- Rest\n  7')).toEqual([
      { kind: 'bullets', items: [[plain('Miete')], [plain('Skonto 20')], [plain('€')], [plain('Rest\n7')]], start: 1, markers: ['', '-', '*', '-'] },
    ]);
  });

  describe('tables', () => {
    const rowTexts = (text: string): string[][] =>
      (parseKcMarkdown(text)[0].table?.rows ?? []).map((row) => row.map((cell) => cell.map((run) => run.text).join('')));

    it('reads header, alignments and body rows with inline formatting in the cells', () => {
      expect(parseKcMarkdown('| a | b | c | d |\n|---|:--|:-:|--:|\n| **x** | `y` | *z* | [w](/u) |')).toEqual([
        {
          kind: 'table',
          items: [],
          start: 1,
          table: {
            aligns: ['start', 'start', 'center', 'end'],
            header: [[plain('a')], [plain('b')], [plain('c')], [plain('d')]],
            rows: [[[bold('x')], [code('y')], [italic('z')], [plain('w (/u)')]]],
          },
        },
      ]);
    });

    it('reads a table without outer pipes and keeps an escaped pipe in its cell', () => {
      expect(rowTexts('a | b\n--- | ---\n1 \\| 2 | `x\\|y`\nlast \\| |')).toEqual([
        ['1 | 2', 'x|y'],
        ['last |', ''],
      ]);
    });

    it('fills missing cells and keeps surplus cells', () => {
      expect(rowTexts('|a|b|\n|---|---|\n|1|\n|1|2|3|')).toEqual([
        ['1', ''],
        ['1', '2', '3'],
      ]);
    });

    it('cuts the table off the paragraph before it and ends it at a line that is no row', () => {
      expect(parseKcMarkdown('Here:\n| a |\n|---|\n| 1 |\nAfter\n\n| b |\n|---|\n- item | x').map((block) => block.kind)).toEqual([
        'paragraph',
        'table',
        'paragraph',
        'table',
        'bullets',
      ]);
      expect(textOf([parseKcMarkdown('One\nTwo\n| a |\n|---|')[0]])).toBe('One\nTwo');
    });

    it('is no table before the delimiter row is there, without one, after a blank line or with another number of columns', () => {
      for (const text of ['| a | b |', '| a | b |\n|', '| a | b |\n|---|', '| a |\n| 1 |', '| a |\n\n|---|', 'a\n---', '```\n| a |\n|---|\n```']) {
        expect(parseKcMarkdown(text).some((block) => block.kind === 'table')).toBe(false);
      }
    });

    it('takes no table with more columns than the limit', () => {
      const header = '|a'.repeat(MAX_COLUMNS + 1);
      expect(parseKcMarkdown(`${header}\n${'|---'.repeat(MAX_COLUMNS + 1)}`)[0].kind).toBe('paragraph');
    });

    it('only ever adds rows and grows the last one while a table streams in', () => {
      const answer = '| a | b |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |';
      let rows = 0;
      for (let length = '| a | b |\n|---|---'.length; length <= answer.length; length++) {
        const blocks = parseKcMarkdown(answer.slice(0, length));
        expect(blocks.map((block) => block.kind)).toEqual(['table']);
        expect(blocks[0].table!.rows.length).toBeGreaterThanOrEqual(rows);
        rows = blocks[0].table!.rows.length;
      }
      expect(rows).toBe(2);
    });

    it('parses long tables, long lists and many would-be delimiter rows in time', () => {
      const table = (repeats: number): string => `${'|a'.repeat(MAX_COLUMNS)}\n${'|---'.repeat(MAX_COLUMNS)}\n${'|x\n'.repeat(repeats)}`;
      const mismatched = (repeats: number): string => '|a|b|\n|---|\n'.repeat(repeats);
      const surplus = (repeats: number): string => `|a|\n|---|\n${'|x|y|z\n'.repeat(repeats)}`;
      const list = (repeats: number): string => '- 5 x\n- y\n'.repeat(repeats);
      for (const [build, repeats] of [[table, 1000], [mismatched, 400], [surplus, 500], [list, 500]] as const) {
        expect(growthWhenFourfold(build, repeats)).toBeLessThan(LINEAR_WHEN_FOURFOLD);
      }
    }, 120000);
  });
});
