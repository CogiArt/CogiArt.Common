// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { readFileSync } from 'fs';
import { join } from 'path';
import { KcShellNoticeService } from '../../core';
import { KcFrameAction, KcFramePanelAction, KcFramePanelState } from '../../frame/outside/kc-frame-contract';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcPanelFrameComponent } from './kc-panel-frame.component';

const CANCEL: KcFramePanelAction = { key: 'cancel', label: 'Cancel', icon: 'cancel' };

@Component({
  selector: 'kc-panel-outside-test-host',
  imports: [KcPanelFrameComponent],
  template: `
    @if (there()) {
      <kc-panel-frame
        role="write"
        roleName="Writer"
        [fill]="true"
        [actions]="actions()"
        [newLabel]="newLabel()"
        [showNew]="showNew()"
        [newDisabled]="newDisabled()"
        (actionChosen)="chosen($event)"
        (cleared)="cleared()"
        (closed)="closed()"
        ><p id="content">first</p></kc-panel-frame
      >
    }
  `,
})
class HostComponent {
  readonly there = signal(true);
  readonly actions = signal<readonly KcFramePanelAction[]>([CANCEL]);
  readonly newLabel = signal<string | undefined>(undefined);
  readonly showNew = signal(true);
  readonly newDisabled = signal(false);
  readonly chosen = vi.fn();
  readonly cleared = vi.fn();
  readonly closed = vi.fn();
}

describe('KcPanelFrameComponent with actions, fill and a head outside', () => {
  const setup = (drawnOutside: boolean) => {
    const handlers = new Set<(action: KcFrameAction) => void>();
    const panel = vi.fn<(state: KcFramePanelState | null) => void>();
    const showAll = vi.fn();
    const outside = {
      chat: { showAll, close: vi.fn(), open: vi.fn(), ...(drawnOutside ? { panel } : {}) },
      onAction: (handler: (action: KcFrameAction) => void) => (handlers.add(handler), () => handlers.delete(handler)),
    };
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation(), { provide: KC_FRAME_OUTSIDE, useValue: outside }] });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const part = <T extends Element>(selector: string) => root.querySelector(selector) as T;
    const act = (action: KcFrameAction) => handlers.forEach((handler) => handler(action));
    return { fixture, host: fixture.componentInstance, part, act, panel, handlers, frame: part<HTMLElement>('kc-panel-frame') };
  };

  it('draws card, head and its actions itself in a window that does not', () => {
    const { frame, part, host, fixture } = setup(false);
    expect([frame.getAttribute('role'), frame.classList.contains('card-outline'), frame.classList.contains('kc-panel-fill')]).toEqual(['region', true, true]);
    const names = () => [...frame.querySelectorAll('.kc-panel-head button')].map((button) => button.getAttribute('aria-label'));
    expect(names()).toEqual(['Cancel', 'All conversations', 'New conversation', 'Close']);

    part<HTMLButtonElement>('.kc-panel-action').click();
    expect(host.chosen.mock.calls).toEqual([['cancel']]);

    host.newLabel.set('Delete the thread');
    host.actions.set([{ ...CANCEL, disabled: true }]);
    fixture.detectChanges();
    expect(names()).toContain('Delete the thread');
    expect(part<HTMLButtonElement>('.kc-panel-action').disabled).toBe(true);
  });

  it('steps back: no head, no card and no second region with the name of the app', () => {
    const { frame, part } = setup(true);

    expect(part('.kc-panel-head')).toBeNull();
    expect([frame.getAttribute('role'), frame.getAttribute('aria-label'), frame.getAttribute('data-role')]).toEqual([null, null, 'write']);
    expect(frame.className).toBe('kc-panel-outside');
    expect(part('.kc-panel-scroll #content')).not.toBeNull();
  });

  it('fills the place it is given when it steps back, and the window when it does not', () => {
    const styles = readFileSync(join(process.cwd(), 'src', 'bar', 'panel', 'kc-panel-frame.component.scss'), 'utf8');

    expect(styles).toMatch(/:host\(\.kc-panel-outside\) \{\s*position: absolute;\s*inset: 0;/);
    expect(styles).toMatch(/:host\(\.kc-panel-fill\) \{[^}]*height: calc\(100dvh - 2 \* var\(--spaceSm\)\);/);
  });

  it('reports what the head shows at once and at every change, and null when it goes', () => {
    const { host, fixture, panel, handlers } = setup(true);
    expect(panel.mock.calls).toEqual([[{ showNew: true, newDisabled: false, newLabel: undefined, actions: [CANCEL] }]]);

    host.newDisabled.set(true);
    host.newLabel.set('Delete the thread');
    host.actions.set([]);
    fixture.detectChanges();
    expect(panel).toHaveBeenCalledTimes(2);
    expect(panel).toHaveBeenLastCalledWith({ showNew: true, newDisabled: true, newLabel: 'Delete the thread', actions: [] });

    host.there.set(false);
    fixture.detectChanges();
    expect(panel).toHaveBeenCalledTimes(3);
    expect(panel).toHaveBeenLastCalledWith(null);
    expect(handlers.size).toBe(0);
  });

  it('does each command of the head once and puts the notice away like its own commands', () => {
    const { host, act, fixture, part } = setup(true);
    const notice = TestBed.inject(KcShellNoticeService).text;
    notice.set('frame.item-jump-failed');
    fixture.detectChanges();
    expect(part('[role="alert"]')).not.toBeNull();

    act({ type: 'panel', command: 'new' });
    expect(notice()).toBeNull();
    act({ type: 'panel', command: 'close' });
    act({ type: 'panel', command: 'action', key: 'cancel' });
    act({ type: 'bell' });

    expect([host.cleared.mock.calls.length, host.closed.mock.calls.length, host.chosen.mock.calls]).toEqual([1, 1, [['cancel']]]);
  });

  it('does nothing for a command it does not offer just then', () => {
    const { host, act, fixture } = setup(true);
    act({ type: 'panel', command: 'action', key: 'other' });
    host.newDisabled.set(true);
    host.actions.set([{ ...CANCEL, disabled: true }]);
    fixture.detectChanges();
    act({ type: 'panel', command: 'new' });
    act({ type: 'panel', command: 'action', key: 'cancel' });
    host.newDisabled.set(false);
    host.showNew.set(false);
    fixture.detectChanges();
    act({ type: 'panel', command: 'new' });

    expect([host.cleared.mock.calls.length, host.chosen.mock.calls.length]).toEqual([0, 0]);
  });

  it('still closes once on Escape in its content', () => {
    const { part, host } = setup(true);

    part('#content').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(host.closed).toHaveBeenCalledOnce();
  });
});
