// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle } from '../testing/dom.testing';
import { KcMarkdownComponent } from './kc-markdown.component';

const FOLDER = dirname(fileURLToPath(import.meta.url));

describe('KcMarkdownComponent', () => {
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
  const tags = (selector: string): string[] => Array.from(host.querySelectorAll(selector)).map((element) => element.textContent ?? '');

  it('shows bold, italic and inline code as elements and the text without its markers', async () => {
    await show('**Die App macht** kurze *Notizen* aus `Mails`.');

    expect(host.textContent).toBe('Die App macht kurze Notizen aus Mails.');
    expect(tags('strong')).toEqual(['Die App macht']);
    expect(tags('em')).toEqual(['Notizen']);
    expect(tags('code')).toEqual(['Mails']);
  });

  it('shows paragraphs, a heading as a bold line, and bulleted and numbered lists', async () => {
    await show('## Heute\nErste Zeile\nzweite Zeile\n\n- eins\n- **zwei**\n\n3. drei\n4. vier');

    expect(tags('p')).toEqual(['Heute', 'Erste Zeile\nzweite Zeile']);
    expect(host.querySelector('p.md-heading')?.textContent).toBe('Heute');
    expect(tags('ul > li')).toEqual(['eins', 'zwei']);
    expect(tags('ol > li')).toEqual(['3. drei', '4. vier']);
    expect(host.querySelector('ol')?.getAttribute('start')).toBe('3');
    expect(host.textContent).toBe('HeuteErste Zeile\nzweite Zeileeinszwei3. drei4. vier');
  });

  it('shows a code block as literal text', async () => {
    await show('```\n<b>**x**</b>\n```');

    expect(tags('pre')).toEqual(['<b>**x**</b>']);
    expect(host.querySelector('b')).toBeNull();
  });

  it('shows a table with column headers, alignment and inline formatting in the cells', async () => {
    await show('| Konto | Modus |\n|:--|--:|\n| **A** | nur \\| melden |\n| B |');

    expect(tags('th[scope="col"]')).toEqual(['Konto', 'Modus']);
    expect(tags('tbody td')).toEqual(['A', 'nur | melden', 'B', '']);
    expect(tags('td > strong')).toEqual(['A']);
    expect(Array.from(host.querySelectorAll('th')).map((cell) => cell.className)).toEqual(['md-align-start', 'md-align-end']);
  });

  it('keeps the rows of a streaming table and adds to them', async () => {
    await show('| a |\n|---|\n| 1 |');
    const first = host.querySelector('tbody tr');
    await show('| a |\n|---|\n| 1 |\n| 2 |');

    expect(host.querySelector('tbody tr')).toBe(first);
    expect(host.querySelectorAll('tbody tr')).toHaveLength(2);
  });

  it('puts a table into the tab order only while it is wider than its place', async () => {
    const resizes: (() => void)[] = [];
    vi.stubGlobal(
      'ResizeObserver',
      class {
        constructor(callback: () => void) {
          resizes.push(callback);
        }
        observe(): void {}
        disconnect(): void {}
      },
    );
    await show('| a |\n|---|\n| 1 |');
    const box = host.querySelector<HTMLElement>('.md-table-scroll')!;
    const resize = async (content: number): Promise<void> => {
      Object.defineProperties(box, { scrollWidth: { value: content, configurable: true }, clientWidth: { value: 100, configurable: true } });
      resizes.forEach((callback) => callback());
      await settle(fixture);
    };

    await resize(200);
    expect(box.getAttribute('tabindex')).toBe('0');
    await resize(100);
    expect(box.hasAttribute('tabindex')).toBe(false);
    vi.unstubAllGlobals();
  });

  it('never turns HTML, scripts, images or links of an answer into elements', async () => {
    const attack = [
      '<script>alert(1)</script>',
      '<img src=x onerror=alert(2)>',
      '**<img src=x onerror=alert(3)>**',
      '[click](javascript:alert(4))',
      '![pic](https://evil.test/x.png)',
      '<a href="https://evil.test">y</a>',
      '- <svg onload=alert(5)>',
      '| <img src=x onerror=alert(6)> | [c](javascript:alert(7)) |\n|---|---|\n| <a href="https://evil.test">z</a> | ![p](https://evil.test/x.png) |',
    ].join('\n\n');
    await show(attack);

    expect(host.querySelector('script, img, a, svg, iframe, [onerror], [onload], [href], [src]')).toBeNull();
    expect(host.textContent).toContain('<script>alert(1)</script>');
    expect(host.textContent).toContain('click');
    expect(host.textContent).toContain('click (javascript:alert(4))');
    expect(host.textContent).toContain('pic (https://evil.test/x.png)');
  });

  it('grows in place while an answer streams in and shows an unclosed marker as text until it closes', async () => {
    const answer = '**Die App macht** Notizen.\n\n- eins\n- zwei';
    await show('**Die App');
    expect(host.textContent).toBe('**Die App');
    expect(host.querySelector('strong')).toBeNull();
    for (let length = 1; length <= answer.length; length++) {
      await show(answer.slice(0, length));
    }

    expect(host.textContent).toBe('Die App macht Notizen.einszwei');
    expect(tags('strong')).toEqual(['Die App macht']);
  });

  it('shows nothing for an empty text', async () => {
    await show('');

    expect(host.textContent).toBe('');
  });

  it('has no innerHTML binding, no sanitizer bypass and no link or image in its template', () => {
    const template = readFileSync(join(FOLDER, 'kc-markdown.component.html'), 'utf8');
    const component = readFileSync(join(FOLDER, 'kc-markdown.component.ts'), 'utf8');

    expect(template).not.toMatch(/innerHTML|outerHTML|bypassSecurityTrust|<a[\s>]|<img|\[href\]|\[src\]/);
    expect(component).not.toMatch(/innerHTML|outerHTML|bypassSecurityTrust|DomSanitizer|Renderer2/);
  });
});
