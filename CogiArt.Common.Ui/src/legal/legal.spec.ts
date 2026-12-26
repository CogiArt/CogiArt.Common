// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import * as legalApi from './index';
import { KcLegalPageComponent, KcLegalSection, KcLegalWindowComponent } from './index';

const SRC = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const read = (...parts: string[]): string => readFileSync(join(SRC, ...parts), 'utf8');

const SECTIONS: readonly KcLegalSection[] = [
  { blocks: [{ kind: 'text', key: 'intro' }] },
  {
    id: 'part-contact',
    titleKey: 'contact-title',
    blocks: [
      { kind: 'text', key: 'contact-lines' },
      { kind: 'list', id: 'part-list', keys: ['first', 'second'] },
      {
        kind: 'links',
        links: [
          { id: 'outside-link', text: 'https://example.org/source', href: 'https://example.org/source' },
          { id: 'inside-link', labelKey: 'back', path: '/start' },
        ],
      },
    ],
  },
];

const TEXTS = {
  title: 'About {{app}}',
  intro: '{{app}} says hello.',
  'contact-title': 'Contact of {{app}}',
  'contact-lines': 'Line one\nLine two',
  first: 'First entry of {{app}}',
  second: 'Second entry',
  back: 'Back',
  'common.close': 'Close',
};

function useTexts(): void {
  const translate = TestBed.inject(TranslateService);
  translate.setTranslation('xx', TEXTS);
  translate.use('xx');
}

describe('public API of @cogiart/common/legal', () => {
  it('exports exactly the intended runtime symbols', () => {
    expect(Object.keys(legalApi).sort()).toEqual(['KcLegalPageComponent', 'KcLegalWindowComponent']);
  });
});

describe('legal page', () => {
  let fixture: ComponentFixture<KcLegalPageComponent>;
  const host = (): HTMLElement => fixture.nativeElement as HTMLElement;

  function create(inputs: Record<string, unknown> = {}): void {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()], providers: [provideRouter([])] });
    useTexts();
    fixture = TestBed.createComponent(KcLegalPageComponent);
    for (const [name, value] of Object.entries({ titleKey: 'title', sections: SECTIONS, params: { app: 'Sample' }, ...inputs })) {
      fixture.componentRef.setInput(name, value);
    }
    fixture.detectChanges();
  }

  it('has one level-1 heading with an id a window can name itself by', () => {
    create();

    const headings = host().querySelectorAll('h1');
    expect(headings.length).toBe(1);
    expect(headings[0].id).toBe('kc-legal-title');
    expect(headings[0].textContent?.trim()).toBe('About Sample');
  });

  it('takes another heading id from the app', () => {
    create({ titleId: 'own-title' });

    expect(host().querySelector('h1')!.id).toBe('own-title');
  });

  it('renders the sections in the order given, with a heading only where one is named', () => {
    create();

    const sections = [...host().querySelectorAll('section')];
    expect(sections.length).toBe(2);
    expect(sections[0].querySelector('h2')).toBeNull();
    expect(sections[1].id).toBe('part-contact');
    expect(sections[1].querySelector('h2')!.textContent?.trim()).toBe('Contact of Sample');
  });

  it('fills the parameters of the app into paragraphs and list entries and keeps the lines of a text', () => {
    create();

    const paragraphs = [...host().querySelectorAll('p.kc-legal-text')].map((entry) => entry.textContent);
    expect(paragraphs).toEqual(['Sample says hello.', 'Line one\nLine two']);
    expect([...host().querySelectorAll('ul#part-list li')].map((entry) => entry.textContent)).toEqual(['First entry of Sample', 'Second entry']);
    expect(read('legal', 'kc-legal-page.component.scss')).toMatch(/\.kc-legal-text\s*\{\s*white-space: pre-line;/);
  });

  it('opens an outside link in a new tab without the opener and keeps a path inside the app', () => {
    create();

    const outside = host().querySelector<HTMLAnchorElement>('#outside-link')!;
    expect(outside.getAttribute('href')).toBe('https://example.org/source');
    expect(outside.getAttribute('target')).toBe('_blank');
    expect(outside.getAttribute('rel')).toBe('noopener noreferrer');
    expect(outside.textContent?.trim()).toBe('https://example.org/source');

    const inside = host().querySelector<HTMLAnchorElement>('#inside-link')!;
    expect(inside.getAttribute('href')).toBe('/start');
    expect(inside.getAttribute('target')).toBeNull();
    expect(inside.textContent?.trim()).toBe('Back');
  });

  it('is a plain column inside a window and a card over the backdrop when it stands alone', () => {
    create();
    expect(host().classList.contains('kc-legal-alone')).toBe(false);

    fixture.componentRef.setInput('alone', true);
    fixture.detectChanges();
    expect(host().classList.contains('kc-legal-alone')).toBe(true);
  });
});

@Component({
  imports: [KcLegalWindowComponent],
  template: `@if (open()) {
    <kc-legal-window [pageKey]="pageKey()" [label]="'Name'" [covered]="covered()" (closed)="closes = closes + 1">
      <p id="projected">Text of the page</p>
    </kc-legal-window>
  }`,
})
class WindowHostComponent {
  readonly open = signal(true);
  readonly pageKey = signal('one');
  readonly covered = signal(false);
  closes = 0;
}

describe('legal window', () => {
  let fixture: ComponentFixture<WindowHostComponent>;
  let opener: HTMLButtonElement;
  const element = <T extends HTMLElement = HTMLElement>(selector: string): T => (fixture.nativeElement as HTMLElement).querySelector<T>(selector)!;
  const press = (key: string, from: Element = element('.kc-legal-window-cross')): KeyboardEvent => {
    const event = new KeyboardEvent('keydown', { key, cancelable: true, bubbles: true });
    from.dispatchEvent(event);
    return event;
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()] });
    useTexts();
    opener = document.body.appendChild(document.createElement('button'));
    opener.focus();
    fixture = TestBed.createComponent(WindowHostComponent);
    document.body.appendChild(fixture.nativeElement as HTMLElement);
    fixture.detectChanges();
    TestBed.tick();
  });

  afterEach(() => {
    fixture.destroy();
    (fixture.nativeElement as HTMLElement).remove();
    opener.remove();
  });

  it('is a modal dialog named by the heading of the page, with a name of its own until there is one', () => {
    const dialog = element('[role="dialog"]');

    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(dialog.getAttribute('aria-labelledby')).toBe('kc-legal-title');
    expect(dialog.getAttribute('aria-label')).toBe('Name');
  });

  it('shows what the app puts into it in the part that scrolls', () => {
    expect(element('.kc-legal-window-body #projected').textContent).toBe('Text of the page');
  });

  it('closes by the cross and by the button, not by a click beside the card', () => {
    element('[role="dialog"]').click();
    expect(fixture.componentInstance.closes).toBe(0);

    element('.kc-legal-window-cross').click();
    element('.kc-legal-window-close').click();
    expect(fixture.componentInstance.closes).toBe(2);
    expect(element('.kc-legal-window-cross').getAttribute('aria-label')).toBe('Close');
    expect(element('.kc-legal-window-close').textContent?.trim()).toBe('Close');
  });

  it('takes Escape from inside the window, so nothing around it sees the key', () => {
    let below = 0;
    const listener = (): number => below++;
    window.addEventListener('keydown', listener);

    const event = press('Escape');

    expect(fixture.componentInstance.closes).toBe(1);
    expect(event.defaultPrevented).toBe(true);
    expect(below).toBe(0);
    window.removeEventListener('keydown', listener);
  });

  it('closes by Escape too when the focus has left the window', () => {
    const event = press('Escape', document.body);

    expect(fixture.componentInstance.closes).toBe(1);
    expect(event.defaultPrevented).toBe(true);
  });

  it('keeps the focus inside after a click beside the card', () => {
    expect(element('[role="dialog"]').getAttribute('tabindex')).toBe('-1');
  });

  it('leaves other keys alone, and Escape too while another window lies above', () => {
    press('Enter');
    fixture.componentInstance.covered.set(true);
    fixture.detectChanges();

    const event = press('Escape');

    expect(fixture.componentInstance.closes).toBe(0);
    expect(event.defaultPrevented).toBe(false);
  });

  it('takes the focus when it opens and gives it back when it goes', async () => {
    expect(document.activeElement).toBe(element('.kc-legal-window-cross'));

    fixture.componentInstance.open.set(false);
    fixture.detectChanges();
    await Promise.resolve();

    expect(document.activeElement).toBe(opener);
    press('Escape', document.body);
    expect(fixture.componentInstance.closes).toBe(0);
  });

  it('starts another page at its top without taking the focus again', () => {
    const body = element('.kc-legal-window-body');
    element('.kc-legal-window-close').focus();
    body.scrollTop = 40;

    fixture.componentInstance.pageKey.set('two');
    fixture.detectChanges();
    TestBed.tick();

    expect(body.scrollTop).toBe(0);
    expect(document.activeElement).toBe(element('.kc-legal-window-close'));
  });
});

describe('the photo behind the legal card', () => {
  const look = read('legal', '_legal-card.scss');

  it('is a slot the app fills, over the window colour', () => {
    expect(look).toMatch(/background-color: var\(--backgroundColorWindow\);\s*background-image: var\(--kcLegalPhoto\);/);
  });

  it('is empty by default, so without a photo of the app only the window colour shows', () => {
    expect(read('core', 'styles', 'standard-styles', 'standard-tokens.scss')).toContain('--kcLegalPhoto: none;');
  });

  it('is the one backdrop of both the window and the page alone', () => {
    for (const file of ['kc-legal-window.component.scss', 'kc-legal-page.component.scss']) {
      expect(read('legal', file), file).toContain('@include legal-card.backdrop;');
    }
  });
});
