// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcFramePanelState } from '../outside/kc-frame-contract';
import { KcOuterPanelComponent } from './kc-outer-panel.component';

const STATE: KcFramePanelState = { showNew: true, newDisabled: false, newLabel: 'Delete the thread', actions: [{ key: 'open', label: 'Open', icon: 'open' }] };

@Component({
  selector: 'kc-outer-panel-test-host',
  imports: [KcOuterPanelComponent],
  template: `<kc-outer-panel [role]="role()" [roleName]="name()" [state]="state()" [showAll]="true" [plain]="plain()" (asked)="asked($event)" (allAsked)="all()" (escaped)="escaped()">
    <div id="apps"><button type="button" id="inside">inside</button></div>
  </kc-outer-panel>`,
})
class HostComponent {
  readonly role = signal<KcBarRoleName | null>('write');
  readonly name = signal('Writer');
  readonly state = signal<KcFramePanelState | null>(STATE);
  readonly plain = signal(false);
  readonly asked = vi.fn();
  readonly all = vi.fn();
  readonly escaped = vi.fn();
}

describe('KcOuterPanelComponent', () => {
  const setup = () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    document.body.append(fixture.nativeElement as HTMLElement);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const part = <T extends Element>(selector: string) => root.querySelector(selector) as T;
    const names = () => [...root.querySelectorAll('.kc-panel-head button')].map((button) => button.getAttribute('aria-label'));
    return { fixture, host: fixture.componentInstance, root, part, names };
  };

  it('is the one region with the name of the app and draws the head with what the app reports', () => {
    const { root, part, names } = setup();
    const regions = [...root.querySelectorAll('[role="region"]')];

    expect(regions.map((region) => region.getAttribute('aria-label'))).toEqual(['Writer']);
    expect(part('.kc-panel-role-icon kc-icon-mouth')).not.toBeNull();
    expect(names()).toEqual(['Open', 'All conversations', 'Delete the thread', 'Close']);
    expect(part('.kc-outer-panel-content #apps')).not.toBeNull();
  });

  it('asks the app for each command once', () => {
    const { host, part } = setup();
    for (const command of ['.kc-panel-action', '.kc-panel-new', '.kc-panel-close', '.kc-panel-all']) part<HTMLButtonElement>(command).click();

    expect(host.asked.mock.calls).toEqual([
      [{ type: 'panel', command: 'action', key: 'open' }],
      [{ type: 'panel', command: 'new' }],
      [{ type: 'panel', command: 'close' }],
    ]);
    expect(host.all).toHaveBeenCalledOnce();
  });

  it('keeps head, focus and content when another app comes, also while that one is still loading', () => {
    const { host, fixture, part, names } = setup();
    const kept = ['.kc-panel-head', '.kc-panel-close', '#apps'].map((selector) => part(selector));
    part<HTMLButtonElement>('.kc-panel-close').focus();

    host.role.set('listen');
    host.name.set('Listener');
    host.state.set(null);
    fixture.detectChanges();

    expect(['.kc-panel-head', '.kc-panel-close', '#apps'].map((selector) => part(selector))).toEqual(kept);
    expect(document.activeElement).toBe(kept[1]);
    expect([part('.kc-panel-role-name').textContent, part('.kc-panel-role-icon kc-icon-ear') !== null]).toEqual(['Listener', true]);
    expect(names()).toEqual(['All conversations', 'Close']);
  });

  it('draws no symbol without a role, for a list that belongs to no app', () => {
    const { host, fixture, part } = setup();
    host.role.set(null);
    fixture.detectChanges();

    expect(part('.kc-panel-role-icon')).toBeNull();
  });

  it('draws neither card nor head around an app that brings its own, and keeps the content', () => {
    const { host, fixture, part } = setup();
    const apps = part('#apps');
    host.plain.set(true);
    fixture.detectChanges();

    expect([part('.kc-panel-head'), part('[role="region"]'), part('.card-outline')]).toEqual([null, null, null]);
    expect(part('#apps')).toBe(apps);
  });

  it('says once that Escape was pressed in the head, keeps it from the page and leaves the content alone', () => {
    const { host, part } = setup();
    const page = vi.fn();
    document.addEventListener('keydown', page);
    const press = (selector: string, init: KeyboardEventInit = {}) => part(selector).dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, ...init }));

    press('.kc-panel-close');
    press('.kc-panel-close', { repeat: true });
    press('.kc-panel-close', { isComposing: true });
    expect([host.escaped.mock.calls.length, page.mock.calls.length]).toEqual([1, 0]);

    press('#inside');
    expect([host.escaped.mock.calls.length, page.mock.calls.length]).toEqual([1, 1]);
    document.removeEventListener('keydown', page);
  });
});
