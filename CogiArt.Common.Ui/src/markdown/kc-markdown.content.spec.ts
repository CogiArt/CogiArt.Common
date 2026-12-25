// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle } from '../testing/dom.testing';
import { KcMarkdownComponent } from './kc-markdown.component';

const SEED = 20261225;
const RANDOM_TEXTS = 1500;
const MAX_PIECES = 24;
const PIECES = [
  '*', '**', '***', '`', '``', '```', '- ', '* ', '+ ', '-', '+', '1. ', '3) ', '07. ', '# ', '## ', '> ', '|', ' | ', '|---|---|', '---', '***',
  '[', ']', '(', ')', '](', '[a](/b.c)', '![d](https://e.test/f*g*h)', '\\', '\\|', '<b>', '_', '~', ':', ',', '.', '/', '"',
  ' ', ' ', ' ', '    ', '\n', '\n', '\n', '\n\n', '\r\n', '5', '12', '3.50', 'CHF', '€', '$', 'a', 'Wort', 'é', 'ß', '中', '🙂', '−7', '\u00a0', '\u2028',
];
// Every character except white space and the characters of markers, and every hyphen with a digit or a currency sign behind it. The
// markers are taken out of both sides first, so that a hyphen before them is judged alike; lostMarkers looks at them.
const CONTENT = /[^\s*`[\]#|\\!:-]|-(?=[^\n]*[\p{N}\p{Sc}])/gu;
const MARKERS = /[*`[\]]/g;
const contentOf = (text: string): string => (text.replace(/\r\n?/g, '\n').replace(MARKERS, '').match(CONTENT) ?? []).join('');

const count = (text: string, char: string): number => text.split(char).length - 1;

const EXAMPLES = [
  '5*3*2', '2*3*4', '2**3**4', 'a**2+b**2', 'x = a**2 + b**2', '5 *3* 2', '(3) *4* 5', '**/bin/**', 'src/**/bin/*.ts', '(*.txt,*.pdf)', '*a*,*b*', '\\*so*',
  '> 100 CHF', '> 5', 'file[1](v2).txt', 'list[0](5)', '[3](4.5)', '+ 41 44 000 00 00', '- 500 CHF', '* 500 CHF', '- CHF 500', '- € 5', '- $5', '- (500)', '- Fr. 500',
  '- ca. 500 CHF', '-500', '- ', '1. ', '- a\n-\n- b', '- a\n- 500 CHF\n+ 20 CHF', '1.\n2. b', '2024. Jahr', '24. Dezember', '# 5 Schrauben', '#  ', '```rm -rf /tmp```',
  '- Raum 5', '- Beratung (3 Stunden)', '- Umsatz: 1000 CHF pro Monat', '- US$ 500', '- ca. CHF 500', '- circa 500 CHF', '- minus 500', '- Skonto 20 CHF', '- Rabatt 5%', '- Anzahlung 20 Franken',
  '* * * * * /usr/local/bin/backup.sh', '*-2024*', '*_backup*', '*rechnung*-2024.pdf', '*test*.{js,ts}', '*foo*.[ch]', '*foo*?.txt', 'find . -name "*backup*"',
  'x = (a+b) *c* d', '5 *x* 3', '2 **a** 3', 'x **2** y', 'a *3* b', '[3](4.5m)', '[Vertrag](Ziff.3)', '- - -', '* * *', '____', '*****', 'A | B\n- | -\n1 | 2', '`5` 3`2 x`', '`` a`b ``', '> a | b', '*[0-9]*', '5` 3` 2', '**/*.ts und **/*.js', '~~5~~', '\\[a](b.c)',
];

describe('KcMarkdownComponent content', () => {
  let fixture: ComponentFixture<KcMarkdownComponent>;
  let host: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [KcMarkdownComponent] });
    fixture = TestBed.createComponent(KcMarkdownComponent);
    host = fixture.nativeElement as HTMLElement;
  });

  const show = async (text: string): Promise<void> => {
    fixture.componentRef.setInput('text', text);
    await settle(fixture);
  };
  const shown = (): string =>
    Array.from(host.querySelectorAll('p, li, pre, th, td'))
      .map((element) => element.textContent + (element.matches('th:not(:last-child), td:not(:last-child)') ? '|' : '\n'))
      .join('');
  const lostMarkers = (text: string): string[] => {
    const has = (selector: string): boolean => host.querySelector(selector) !== null;
    const explained: Record<string, boolean> = {
      '*': has('strong, em, ul > li:not(.md-marked), hr'),
      '`': has('code, pre'),
      '[': text.includes(']('),
      ']': text.includes(']('),
      '!': text.includes(']('),
      '#': has('.md-heading'),
      '-': has('ul > li:not(.md-marked), hr, table'),
      '|': has('table'),
      '\\': has('table'),
    };
    const lost = (char: string): number => count(text, char) - count(host.textContent ?? '', char);
    const lostSigns = has('strong, em, hr, table') || lost('-') + lost('*') === host.querySelectorAll('ul > li:not(.md-marked)').length ? [] : ['sign'];
    return [...lostSigns, ...Object.keys(explained).filter((char) => !explained[char] && lost(char) !== 0)];
  };
  const tags = (selector: string): string[] => Array.from(host.querySelectorAll(selector)).map((element) => element.textContent ?? '');

  it.each(EXAMPLES.filter((text) => !/^(?:- |1\. |- a\n-\n- b|- a\n- 500 CHF\n\+ 20 CHF|1\.\n2\. b|2024\. Jahr|24\. Dezember|`5` 3`2 x`)$/.test(text)))(
    'shows %j exactly as written',
    async (text) => {
      await show(text);

      expect(host.textContent).toBe(text.trimEnd());
      expect(host.querySelector('strong, em, code, ul > li:not(.md-marked), ol, table, hr')).toBeNull();
    },
  );

  it.each([
    ['24. Dezember', '24. Dezember'],
    ['- a\n- 500 CHF\n+ 20 CHF', 'a- 500 CHF+ 20 CHF'],
    ['1.\n2. b', '1.2. b'],
    ['3. a\n7. b\n9. c', '3. a7. b9. c'],
    ['01. a\n1) b', '01. a1) b'],
    ['`5` 3`2 x`', '5 3`2 x`'],
    ['[Bank](https://a.test) ![](x.test)', 'Bank (https://a.test) ![](x.test)'],
    ['Die 5 *besten* Lieferanten', 'Die 5 besten Lieferanten'],
  ])('shows %j as %j', async (text, expected) => {
    await show(text);

    expect(host.textContent).toBe(expected);
  });

  it('keeps items without text, surplus cells, the language of a code block and indentation', async () => {
    await show('- a\n- \n- b\n\n1. \n2. c\n\n| A |\n|---|\n| 1 | 2 |\n\n# | N\n--- | ---\n\n```sh -x\n```js\n5*3\n```\n  in');

    expect(tags('ul > li')).toEqual(['a', '', 'b']);
    expect(tags('ol > li')).toEqual(['1. ', '2. c']);
    expect(tags('td')).toEqual(['1', '2']);
    expect(tags('th')).toEqual(['A', '#', 'N']);
    expect(tags('td.md-align-start')).toEqual(['1', '2']);
    expect(tags('p.md-language')).toEqual(['sh -x']);
    expect(tags('pre')).toEqual(['```js\n5*3']);
    expect(tags('p.md-paragraph')).toEqual(['  in']);
  });

  it('still formats clear markers', async () => {
    await show('**Konto:** 5, (*neu*), „**Titel**“, **500 CHF**, **-5%**, ***beides***, **`x*y`**, **[a](/b.c)** und **Netto**-Preis.\n- [ ] **Anna**\n---');

    expect(tags('strong')).toEqual(['Konto:', 'Titel', '500 CHF', '-5%', 'beides', 'a (/b.c)', 'Netto', 'Anna']);
    expect(tags('em')).toEqual(['neu', 'beides']);
    expect(tags('code')).toEqual(['x*y']);
    expect(tags('ul > li')).toEqual(['[ ] Anna']);
    expect(host.querySelectorAll('hr')).toHaveLength(1);
  });

  it('keeps every character except clear markers in order, for the examples and all their beginnings', async () => {
    for (const text of [...EXAMPLES, EXAMPLES.join('\n'), EXAMPLES.join('\n\n')]) {
      const step = Math.ceil(text.length / 40);
      for (let length = text.length; length > 0; length -= step) {
        await show(text.slice(0, length));
        expect(contentOf(shown()), JSON.stringify(text.slice(0, length))).toBe(contentOf(text.slice(0, length)));
        expect(lostMarkers(text.slice(0, length)), JSON.stringify(text.slice(0, length))).toEqual([]);
      }
    }
  }, 60000);

  it('keeps every character except clear markers in order, for random texts, and never makes an element that acts', async () => {
    let state = SEED;
    const random = (limit: number): number => {
      state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
      return Math.floor((state / 2 ** 32) * limit);
    };
    for (let round = 0; round < RANDOM_TEXTS; round++) {
      const text = Array.from({ length: 1 + random(MAX_PIECES) }, () => PIECES[random(PIECES.length)]).join('');
      await show(text);
      expect(contentOf(shown()), JSON.stringify(text)).toBe(contentOf(text));
      expect(lostMarkers(text), JSON.stringify(text)).toEqual([]);
      expect(host.querySelector('a, img, b, script, [href], [src]')).toBeNull();
      expect(tags('ul > li:not(.md-marked)').filter((item) => /[\p{N}\p{Sc}]/u.test(item))).toEqual([]);
    }
  }, 120000);
});
