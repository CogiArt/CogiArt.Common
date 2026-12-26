// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { KC_APP_NAME, KcShellBridgeService, KcShellMessage, KcShellRole, KcShellRoleName } from '../../core';
import en from '../i18n/en.json';
import { KcAppSectionsComponent } from './kc-app-sections.component';
import { KcHouseNavService } from '../house/kc-house-nav.service';
import { KcSectionJumpService } from './kc-section-jump.service';
import { KcSectionPage } from './kc-section-page.type';
import { KC_SECTIONS_CONFIG } from './kc-sections-config.token';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';

const role = (name: KcShellRole['role'], label: string, state: KcShellRole['state'] = 'answers'): KcShellRole => ({ role: name, name: label, state, handover: true });
const ALL = [role('conduct', 'Gamma'), role('write', 'Beta'), role('listen', 'Alpha')];

@Component({
  imports: [KcAppSectionsComponent],
  template: '<kc-app-sections [page]="page()" [role]="own"><div kcSectionOwn><input class="own-field" /></div></kc-app-sections>',
})
class HostComponent {
  readonly page = signal<KcSectionPage>('settings');
  own: KcShellRoleName = 'write';
}

describe('KcAppSectionsComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HTMLElement;
  let listeners: Set<(message: KcShellMessage) => void>;
  let navigations: string[];
  let requested: number;
  let frame: { readonly ownAddress: string | null } | null;
  const listening = signal(true);
  const roles = signal<readonly KcShellRole[] | null>(null);
  const bridge = {
    listening,
    roles,
    start: () => undefined,
    requestRoles: () => requested++,
    navigate: (path: string) => navigations.push(path),
    onMessage: (listener: (message: KcShellMessage) => void) => {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  };
  const post = (message: KcShellMessage): void => {
    listeners.forEach((listener) => listener(message));
    fixture.detectChanges();
  };

  const headings = (): string[] => [...host.querySelectorAll('h2')].map((element) => (element.querySelector('.kc-sections-name') ?? element).textContent!.trim());
  const row = (key: string): HTMLElement | null => host.querySelector('#kc-section-' + key);
  const jumpButton = (key: string): HTMLButtonElement | null => row(key)!.querySelector('button.kc-sections-open');

  const render = (own: KcShellRoleName = 'write'): void => {
    fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.own = own;
    fixture.detectChanges();
    host = fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    listeners = new Set();
    navigations = [];
    requested = 0;
    listening.set(true);
    frame = null;
    roles.set(ALL);
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideRouter([{ path: '**', children: [] }]),
        { provide: KcShellBridgeService, useValue: bridge },
        { provide: KC_APP_NAME, useValue: 'Own app' },
        { provide: KC_FRAME_OUTSIDE, useFactory: () => frame },
      ],
    });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', en);
    translate.use('en');
  });

  it.each(['listen', 'write', 'conduct'] as const)('has the same order for every role: %s', (own) => {
    render(own);

    expect(headings()).toEqual(['For all apps', 'Alpha', 'Beta', 'Gamma']);
    expect(row(own)!.querySelector('.own-field')).not.toBeNull();
    expect(host.querySelectorAll('button.kc-sections-open')).toHaveLength(2);
  });

  it('gives every app heading the icon and the colour of its role', () => {
    render();

    for (const role of ['listen', 'write', 'conduct']) {
      const heading = row(role)!.querySelector('h2 .section-header, h2 .kc-sections-line')!;
      expect(heading.querySelector('svg:not([data-icon])'), role).not.toBeNull();
      expect(heading.classList, role).toContain('section-role-' + role);
    }
    expect(row('all')!.querySelector('h2 svg')).toBeNull();
  });

  it.each(['settings', 'profile'] as const)('with a house shows only the part of the own app on %s', (page) => {
    TestBed.inject(KcHouseNavService).shared.set(true);
    render();
    fixture.componentInstance.page.set(page);
    fixture.detectChanges();

    expect(headings()).toEqual(['Beta']);
    expect(row('all')).toBeNull();
    expect(host.querySelector('.kc-sections-row, .kc-sections-pointer')).toBeNull();
    expect(host.querySelector('.own-field')).not.toBeNull();
  });

  it('inside a frame draws no heading for the app and leaves its sections on the shared level', () => {
    frame = { ownAddress: null };
    render();

    expect(headings()).toEqual([]);
    expect(row('write')!.getAttribute('aria-label')).toBe('Beta');
    expect(row('write')!.getAttribute('role')).toBe('region');
    expect(host.querySelector('.kc-sections-own')).toBeNull();
    expect(row('write')!.querySelector('.own-field')).not.toBeNull();
  });

  it('wraps the own content, so a heading inside it can be one step smaller', () => {
    render();

    expect(host.querySelector('.kc-sections-own .own-field')).not.toBeNull();
  });

  it('gives a missing app no row', () => {
    roles.set([role('listen', 'Alpha'), role('write', 'Beta')]);
    render();

    expect(headings()).toEqual(['For all apps', 'Alpha', 'Beta']);
    expect(row('conduct')).toBeNull();
    expect(document.querySelector('#kc-section-conduct')).toBeNull();
  });

  it('shows a row as a real button with name and state', () => {
    render();

    const button = jumpButton('listen')!;
    expect(button.getAttribute('type')).toBe('button');
    expect(button.textContent).toContain('Alpha');
    expect(button.textContent).toContain('Open');
  });

  it('shows an app that does not answer without a jump, with "Try again"', () => {
    roles.set([role('listen', 'Alpha', 'silent'), role('write', 'Beta')]);
    render();

    expect(jumpButton('listen')).toBeNull();
    expect(row('listen')!.textContent).toContain('Alpha does not answer');
    row('listen')!.querySelector('button')!.click();
    expect(requested).toBe(1);
    expect(navigations).toEqual([]);
  });

  it('asks the shell to open the other section at the height of its row', () => {
    render();
    row('listen')!.getBoundingClientRect = () => ({ top: 239.6 }) as DOMRect;

    jumpButton('listen')!.click();

    expect(navigations).toEqual(['/__shell/open?role=listen&page=settings&top=240']);
  });

  it('keeps the height inside the window', () => {
    render();
    row('listen')!.getBoundingClientRect = () => ({ top: -80 }) as DOMRect;
    jumpButton('listen')!.click();
    row('listen')!.getBoundingClientRect = () => ({ top: 99999 }) as DOMRect;
    jumpButton('listen')!.click();

    expect(navigations.map((path) => path.split('top=')[1])).toEqual(['0', String(window.innerHeight)]);
  });

  it('asks for the profile page on the profile page', () => {
    render();
    fixture.componentInstance.page.set('profile');
    fixture.detectChanges();

    jumpButton('conduct')!.click();

    expect(navigations[0]).toContain('page=profile');
  });

  it('shows a failed jump in its row, also after the roles that follow, until the next try', () => {
    render();

    post({ type: 'open-result', role: 'listen', status: 'failed', reason: 'unavailable' });
    roles.set([...ALL]);
    fixture.detectChanges();

    expect(row('listen')!.querySelector('[role="alert"]')?.textContent).toContain('Alpha could not be opened');
    expect(row('conduct')!.querySelector('[role="alert"]')).toBeNull();
    jumpButton('listen')!.click();
    fixture.detectChanges();
    expect(row('listen')!.querySelector('[role="alert"]')).toBeNull();
  });

  it('shows no rows in a plain browser and calls the first section "General"', () => {
    listening.set(false);
    roles.set(null);
    render();

    expect(headings()).toEqual(['General', 'Own app']);
  });

  it('says "For all apps" in the shell before the apps are listed', () => {
    roles.set(null);
    render();

    expect(headings()).toEqual(['For all apps', 'Own app']);
  });

  it('keeps unsaved input of the own section when the apps are listed later', () => {
    roles.set(null);
    render();
    host.querySelector<HTMLInputElement>('.own-field')!.value = 'typed';

    roles.set(ALL);
    fixture.detectChanges();

    expect(host.querySelector<HTMLInputElement>('.own-field')!.value).toBe('typed');
  });

  it('points from the empty first settings section to the profile', () => {
    render();

    expect(row('all')!.textContent).toContain('Theme and language');
    expect(row('all')!.querySelector('a')?.getAttribute('href')).toBe('/profile');
    fixture.componentInstance.page.set('profile');
    fixture.detectChanges();
    expect(row('all')!.querySelector('a')).toBeNull();
  });

  it('takes a waiting jump for its page and focuses the heading', () => {
    render();
    const jumps = TestBed.inject(KcSectionJumpService);

    post({ type: 'open', page: 'settings', section: 'write', top: 120 });
    TestBed.tick();

    expect(jumps.pending()).toBeNull();
    expect(document.activeElement?.textContent?.trim()).toBe('Beta');
  });

  it('leaves a jump for the other page waiting', () => {
    render();

    post({ type: 'open', page: 'profile', section: 'write', top: 120 });

    expect(TestBed.inject(KcSectionJumpService).pending()?.page).toBe('profile');
  });

  it('moves to the section named in the address', async () => {
    await TestBed.inject(Router).navigateByUrl('/settings#kc-section-write');
    render();
    await fixture.whenStable();

    expect(document.activeElement?.textContent?.trim()).toBe('Beta');
  });

  afterEach(() => {
    document.querySelectorAll('ngb-modal-window').forEach((element) => element.remove());
    host.remove();
  });

  describe('after "Try again"', () => {
    const silent = [role('listen', 'Alpha', 'silent'), role('write', 'Beta')];
    const retry = (): HTMLButtonElement => row('listen')!.querySelector('button.kc-sections-retry') as HTMLButtonElement;
    const answerRoles = async (listed: readonly KcShellRole[]): Promise<void> => {
      roles.set(listed);
      post({ type: 'roles', self: 'write', roles: listed });
      await fixture.whenStable();
      TestBed.tick();
    };
    const tryAgain = async (): Promise<void> => {
      roles.set(silent);
      render();
      document.body.appendChild(host);
      retry().focus();
      retry().click();
      fixture.detectChanges();
    };

    it('goes to the open button of the row once the app answers', async () => {
      await tryAgain();

      await answerRoles(ALL);

      expect(document.activeElement).toBe(jumpButton('listen'));
    });

    it('announces that the app still does not answer', async () => {
      await tryAgain();
      expect(host.querySelector('[role="status"]')!.textContent!.trim()).toBe('');

      await answerRoles(silent);

      expect(host.querySelector('[role="status"]')!.textContent!.trim()).toBe('Alpha still does not answer');
      expect(document.activeElement).toBe(retry());
    });
  });

  it('does not move the focus while a modal is open', () => {
    render();
    document.body.appendChild(host);
    const modal = document.body.appendChild(document.createElement('ngb-modal-window'));
    modal.appendChild(document.createElement('button')).focus();
    const before = document.activeElement;

    post({ type: 'open', page: 'settings', section: 'write', top: 120 });
    TestBed.tick();

    expect(document.activeElement).toBe(before);
  });

  it("moves to another app's section named in the address once the apps are listed", async () => {
    roles.set(null);
    await TestBed.inject(Router).navigateByUrl('/settings#kc-section-listen');
    render();
    await fixture.whenStable();
    document.body.appendChild(host);

    roles.set(ALL);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.activeElement?.tagName).toBe('H2');
    expect(document.activeElement?.textContent).toContain('Alpha');

    (document.activeElement as HTMLElement).blur();
    roles.set([...ALL]);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(document.activeElement).toBe(document.body);
  });

  it('shows a refused jump itself when the app has no notifier', async () => {
    Object.assign(TestBed.inject(KC_SECTIONS_CONFIG), { hasUnsavedInput: () => true });
    await TestBed.inject(Router).navigateByUrl('/settings');
    render();

    post({ type: 'open', page: 'profile', section: 'write', top: 0 });
    TestBed.tick();
    await fixture.whenStable();

    expect(host.querySelector('.kc-sections-refused')?.textContent).toContain('unsaved input');

    await TestBed.inject(Router).navigateByUrl('/notes');
    fixture.detectChanges();

    expect(host.querySelector('.kc-sections-refused')).toBeNull();
  });
});
