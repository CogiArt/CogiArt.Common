// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateService } from '@ngx-translate/core';
import { documentWithShell, FakeShell, fakeShell } from '../testing/fake-shell.testing';
import { settle } from '../testing/dom.testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KcHouseNavService } from './house/kc-house-nav.service';
import { KcIconTrayComponent } from './icons/kc-icon-tray.component';
import { KcAppFrameComponent } from './kc-app-frame.component';
import { KcFramePage } from './kc-frame-page.interface';
import { KcOuterFrameComponent } from './outer/kc-outer-frame.component';
import { KcFrameShell } from './outside/kc-frame-contract';
import { KC_FRAME_OUTSIDE } from './outside/kc-frame-outside.token';

const page = (count?: number): KcFramePage => ({ id: 'drafts', path: '/drafts', label: 'Drafts', icon: KcIconTrayComponent, symbol: 'notes', ...(count === undefined ? {} : { count }) });
const link = (host: HTMLElement): HTMLElement => host.querySelector<HTMLElement>('#kc-frame-nav-drafts')!;
const shown = (host: HTMLElement): [string | null, string | null] => [
  link(host).querySelector('.kc-frame-nav-count')?.textContent?.trim() ?? null,
  link(host).getAttribute('aria-label'),
];

describe('the count of a page in the rail', () => {
  const create = async (count?: number): Promise<{ fixture: ComponentFixture<KcAppFrameComponent>; host: HTMLElement }> => {
    TestBed.configureTestingModule({ providers: [kcTestConfig(), provideRouter([]), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('pages', [page(count)]);
    await settle(fixture);
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  it.each([undefined, 0, -1, 1.5, Number.NaN, Number.POSITIVE_INFINITY])('shows nothing for %s', async (count) => {
    const { host } = await create(count);
    expect(shown(host)).toEqual([null, 'Drafts']);
  });

  it.each([
    [1, '1', 'Drafts, 1 waiting'],
    [3, '3', 'Drafts, 3 waiting'],
    [99, '99', 'Drafts, 99 waiting'],
    [100, '99+', 'Drafts, more than 99 waiting'],
    [1500, '99+', 'Drafts, more than 99 waiting'],
  ])('shows %s as %s and names it', async (count, text, name) => {
    const { host } = await create(count);
    expect(shown(host)).toEqual([text, name]);
    expect(link(host).querySelector('.kc-frame-nav-count')?.getAttribute('aria-hidden')).toBe('true');
  });

  it.each([
    ['de', 'Drafts, 1 wartet', 'Drafts, 3 warten', 'Drafts, mehr als 99 warten'],
    ['en', 'Drafts, 1 waiting', 'Drafts, 3 waiting', 'Drafts, more than 99 waiting'],
    ['fr', 'Drafts, 1 en attente', 'Drafts, 3 en attente', 'Drafts, plus de 99 en attente'],
    ['it', 'Drafts, 1 in attesa', 'Drafts, 3 in attesa', 'Drafts, più di 99 in attesa'],
  ])('names the count in %s', async (language, one, several, more) => {
    const { fixture, host } = await create(1);
    TestBed.inject(TranslateService).use(language);
    const names: (string | null)[] = [];
    for (const count of [1, 3, 100]) {
      fixture.componentRef.setInput('pages', [page(count)]);
      await settle(fixture);
      names.push(shown(host)[1]);
    }
    expect(names).toEqual([one, several, more]);
  });

  it('keeps the query in the path of a page', async () => {
    const { fixture, host } = await create();
    fixture.componentRef.setInput('pages', [{ ...page(), path: '/drafts?open=a%26b' }]);
    await settle(fixture);
    expect(link(host).getAttribute('href')).toBe('/drafts?open=a%26b');
  });

  it('keeps the link and its focus when the count changes', async () => {
    const { fixture, host } = await create(3);
    const before = link(host);
    before.focus();

    for (const count of [4, 0, 120]) {
      fixture.componentRef.setInput('pages', [page(count)]);
      await settle(fixture);
      expect(link(host)).toBe(before);
      expect(document.activeElement).toBe(before);
    }
  });

  it('shows no count while nobody is signed in', async () => {
    const { fixture, host } = await create(3);
    fixture.componentRef.setInput('signedOut', true);
    await settle(fixture);
    expect(shown(host)).toEqual([null, 'Drafts']);
  });
});

describe('the count of a page in the report to a frame outside', () => {
  it('follows a change, is left out without a number, is limited and repeats nothing', async () => {
    const reports: (KcFrameShell | null)[] = [];
    TestBed.configureTestingModule({
      providers: [
        kcTestConfig(),
        provideRouter([]),
        kcTestTranslation(),
        { provide: KC_FRAME_OUTSIDE, useValue: { report: (shell: KcFrameShell | null) => reports.push(shell), onAction: () => () => undefined, othersUnsaved: () => false } },
      ],
    });
    useEnglish();
    const fixture = TestBed.createComponent(KcAppFrameComponent);
    const show = async (count?: number): Promise<void> => {
      fixture.componentRef.setInput('pages', [page(count)]);
      await settle(fixture);
    };
    const last = (): unknown => reports.at(-1)?.pages[0];
    const plain = { id: 'drafts', label: 'Drafts', path: '/drafts', symbol: 'notes' };

    await show();
    expect(last()).toStrictEqual(plain);
    await show(3);
    expect(last()).toStrictEqual({ ...plain, count: 3 });
    const before = reports.length;
    await show(3);
    expect(reports.length).toBe(before);
    await show(4);
    expect(reports.length).toBe(before + 1);
    expect(last()).toStrictEqual({ ...plain, count: 4 });
    await show(1500);
    expect(last()).toStrictEqual({ ...plain, count: 999 });
    await show(0);
    expect(last()).toStrictEqual(plain);
  });
});

describe('the count of a page from an app to the frame outside it', () => {
  it('shows there what the app reports', async () => {
    const reports: (KcFrameShell | null)[] = [];
    TestBed.configureTestingModule({
      providers: [
        kcTestConfig(),
        provideRouter([]),
        kcTestTranslation(),
        { provide: KC_FRAME_OUTSIDE, useValue: { report: (shell: KcFrameShell | null) => reports.push(shell), onAction: () => () => undefined, othersUnsaved: () => false } },
      ],
    });
    useEnglish();
    const app = TestBed.createComponent(KcAppFrameComponent);
    app.componentRef.setInput('pages', [page(12)]);
    await settle(app);
    const report = reports.at(-1)!;
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [kcTestConfig(), provideRouter([]), kcTestTranslation()] });
    useEnglish();
    const outer = TestBed.createComponent(KcOuterFrameComponent);
    outer.componentRef.setInput('apps', [{ id: 'notes', title: 'Notes', role: 'write' }]);
    outer.componentRef.setInput('front', 'notes');
    outer.componentRef.setInput('shell', structuredClone(report));
    await settle(outer);

    expect(shown(outer.nativeElement as HTMLElement)).toEqual(['12', 'Drafts, 12 waiting']);
  });
});

describe('the count of a page and the report to the desktop app', () => {
  let shell: FakeShell;
  let fixture: ComponentFixture<KcAppFrameComponent>;

  const settleShell = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(500);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
  };
  const setup = async (): Promise<void> => {
    shell = fakeShell(2, true, undefined, undefined, undefined, true);
    TestBed.configureTestingModule({ providers: [kcTestConfig(), kcTestTranslation(), provideRouter([]), { provide: DOCUMENT, useValue: documentWithShell(shell) }] });
    fixture = TestBed.createComponent(KcAppFrameComponent);
    fixture.componentRef.setInput('sharedInHouse', true);
    fixture.componentRef.setInput('pages', [page(3)]);
    fixture.detectChanges();
    await settleShell();
  };
  const addresses = (): string[] => shell.navigations.filter((address) => address.startsWith('/__shell/nav#'));

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('never carries a field beyond those it had', async () => {
    const report = vi.spyOn(KcHouseNavService.prototype, 'report');
    await setup();

    expect(report.mock.calls.at(-1)![0].map((item) => Object.keys(item))).toEqual([['id', 'label', 'icon']]);
    expect(JSON.parse(decodeURIComponent(addresses()[0].split('#')[1]))).toStrictEqual({ items: [{ id: 'drafts', label: 'Drafts', icon: 'notes' }] });
    report.mockRestore();
  });

  it('is not sent again when only a count changes', async () => {
    await setup();
    expect(addresses().length).toBe(1);
    const sent = [...shell.navigations];

    for (const count of [4, 0, 120]) {
      fixture.componentRef.setInput('pages', [page(count)]);
      fixture.detectChanges();
      await settleShell();
    }

    expect(shell.navigations).toEqual(sent);
  });
});

describe('the count of a page in the frame outside', () => {
  const shellWith = (count: unknown): KcFrameShell =>
    ({
      role: 'write',
      title: 'Notes',
      path: '/drafts',
      startPath: '',
      pages: [{ id: 'drafts', label: 'Drafts', path: '/drafts', symbol: 'notes', ...(count === undefined ? {} : { count }) }],
      profilePath: '/profile',
      settingsPath: '/settings',
      footer: [],
      search: null,
      filter: null,
      bell: null,
      signOut: { busy: false },
    }) as unknown as KcFrameShell;

  const create = async (count: unknown): Promise<{ fixture: ComponentFixture<KcOuterFrameComponent>; host: HTMLElement }> => {
    TestBed.configureTestingModule({ providers: [kcTestConfig(), provideRouter([]), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(KcOuterFrameComponent);
    fixture.componentRef.setInput('apps', [{ id: 'notes', title: 'Notes', role: 'write' }]);
    fixture.componentRef.setInput('front', 'notes');
    fixture.componentRef.setInput('shell', shellWith(count));
    await settle(fixture);
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  it.each<[string, unknown]>([
    ['no field', undefined],
    ['zero', 0],
    ['text', '3'],
    ['markup', '<b>3</b>'],
    ['NaN', Number.NaN],
    ['infinity', Number.POSITIVE_INFINITY],
    ['a negative number', -1],
    ['a fraction', 1.5],
    ['a number above 999', 1000],
    ['an object', { valueOf: () => 3 }],
    ['a list', [3]],
    ['true', true],
    ['null', null],
  ])('takes %s as no count and keeps the page', async (_case, count) => {
    const { host } = await create(count);
    expect(link(host).getAttribute('href')).toBe('/notes/drafts');
    expect(shown(host)).toEqual([null, 'Drafts']);
  });

  it.each([
    [1, '1', 'Drafts, 1 waiting'],
    [999, '99+', 'Drafts, more than 99 waiting'],
  ])('takes %s', async (count, text, name) => {
    const { host } = await create(count);
    expect(shown(host)).toEqual([text, name]);
  });

  it('follows the next report of the app', async () => {
    const { fixture, host } = await create(3);
    fixture.componentRef.setInput('shell', shellWith(5));
    await settle(fixture);
    expect(shown(host)).toEqual(['5', 'Drafts, 5 waiting']);
    fixture.componentRef.setInput('shell', shellWith(undefined));
    await settle(fixture);
    expect(shown(host)).toEqual([null, 'Drafts']);
  });
});
