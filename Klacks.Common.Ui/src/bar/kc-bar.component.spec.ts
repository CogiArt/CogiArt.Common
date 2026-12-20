// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KcBarAboveDirective } from './kc-bar-above.directive';
import { KcBarBelowDirective } from './kc-bar-below.directive';
import { KcBarTranscriptDirective } from './kc-bar-transcript.directive';
import { KcBarEscapeScopeName } from './kc-bar-escape-scope.type';
import { KcBarPointer } from './kc-bar-pointer.interface';
import { KcBarFieldActionsDirective } from './kc-bar-field-actions.directive';
import { KcBarMove } from './kc-bar-move.interface';
import { KcBarReplaceDirective } from './kc-bar-replace.directive';
import { KcBarRole } from './kc-bar-role.constants';
import { KcBarRoleName } from './kc-bar-role.type';
import { KcBarSegmentsDirective } from './kc-bar-segments.directive';
import { KcBarStatusDirective } from './kc-bar-status.directive';
import { KcBarTrailingDirective } from './kc-bar-trailing.directive';
import { KC_BAR_GRIP_STEP } from './kc-bar.constants';
import { KcBarComponent } from './kc-bar.component';

@Component({
  selector: 'kc-bar-test-host',
  imports: [
    KcBarComponent,
    KcBarAboveDirective,
    KcBarBelowDirective,
    KcBarTranscriptDirective,
    KcBarStatusDirective,
    KcBarSegmentsDirective,
    KcBarReplaceDirective,
    KcBarFieldActionsDirective,
    KcBarTrailingDirective,
  ],
  template: `
    <kc-bar
      [role]="role()"
      roleName="Listener"
      [canFold]="canFold()"
      [conversationShown]="shown()"
      [escapeScope]="scope()"
      (foldRequested)="fold()"
      (moveStarted)="started()"
      (movedBy)="moved($event)"
      (moveReset)="reset()"
      (conversationToggled)="toggled()"
      (escaped)="escaped()"
      (pointerMoved)="pointerMoved($event)"
      (pointerEnded)="pointerEnded($event)"
    >
      <div kcBarTrailing id="trailing"></div>
      <div kcBarFieldActions id="actions"></div>
      <input id="field" />
      <div kcBarReplace id="replace"></div>
      <div kcBarSegments id="segments"></div>
      <div kcBarStatus id="status"></div>
      <div kcBarAbove id="above"></div>
      <div kcBarTranscript id="transcript"></div>
      <div kcBarBelow id="below"></div>
    </kc-bar>
  `,
})
class HostComponent {
  readonly role = signal<KcBarRoleName>(KcBarRole.LISTEN);
  readonly canFold = signal(true);
  readonly shown = signal(false);
  readonly fold = vi.fn();
  readonly started = vi.fn();
  readonly moved = vi.fn<(move: KcBarMove) => void>();
  readonly reset = vi.fn();
  readonly toggled = vi.fn();
  readonly escaped = vi.fn();
  readonly scope = signal<KcBarEscapeScopeName>('bar');
  readonly pointerMoved = vi.fn<(p: KcBarPointer) => void>();
  readonly pointerEnded = vi.fn<(p: KcBarPointer) => void>();
  readonly bar = viewChild.required(KcBarComponent);
}

describe('KcBarComponent', () => {
  const setup = () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const part = <T extends Element>(selector: string): T => root.querySelector(selector) as T;
    return { fixture, host: fixture.componentInstance, root, part };
  };

  afterEach(() => TestBed.resetTestingModule());

  it('renders the slots in the design order', () => {
    const { root } = setup();
    const order = ['above', 'status', 'segments', 'field', 'replace', 'actions', 'trailing', 'below', 'transcript'].map((id) => root.querySelector('#' + id) as Element);

    for (let index = 1; index < order.length; index++) {
      expect(order[index - 1].compareDocumentPosition(order[index]) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    }
  });

  it('puts the above slot outside the row and everything else inside it', () => {
    const { part } = setup();
    const row = part<HTMLElement>('[role="group"]');

    expect(row.contains(part('#above'))).toBe(false);
    expect(row.contains(part('#field'))).toBe(true);
    expect(row.contains(part('#trailing'))).toBe(true);
  });

  it('is a group labelled with the role name and the bar label', () => {
    const { part } = setup();

    expect(part('[role="group"]').getAttribute('aria-label')).toBe('Listener: Input bar');
  });

  it('shows the role icon with the role name and the stripe class of the role', () => {
    const { part, host, fixture } = setup();
    const icon = part<HTMLElement>('.kc-bar-role-icon');

    expect(icon.getAttribute('title')).toBe('Listener');
    expect(icon.getAttribute('aria-label')).toBe('Listener');
    expect(part('[role="group"]').classList).toContain('kc-bar-role-listen');

    host.role.set(KcBarRole.CONDUCT);
    fixture.detectChanges();

    expect(part('[role="group"]').classList).toContain('kc-bar-role-conduct');
    expect(part('[role="group"]').classList).not.toContain('kc-bar-role-listen');
  });

  it('throws a clear error for an unknown role', () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.role.set('pilot' as KcBarRoleName);

    expect(() => fixture.detectChanges()).toThrow(/Unknown bar role "pilot"/);
  });

  describe('grip', () => {
    it('starts a move on a primary-button mousedown only', () => {
      const { part, host } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');

      grip.dispatchEvent(new MouseEvent('mousedown', { button: 2, bubbles: true }));
      grip.dispatchEvent(new MouseEvent('mousedown', { button: 1, bubbles: true }));
      expect(host.started).not.toHaveBeenCalled();

      grip.dispatchEvent(new MouseEvent('mousedown', { button: 0, bubbles: true }));
      expect(host.started).toHaveBeenCalledTimes(1);
    });

    it('moves by the fixed step with the arrow keys', () => {
      const { part, host } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');
      const press = (key: string) => grip.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));

      press('ArrowLeft');
      press('ArrowRight');
      press('ArrowUp');
      press('ArrowDown');

      expect(host.moved.mock.calls.map(([move]) => move)).toEqual([
        { dx: -KC_BAR_GRIP_STEP, dy: 0 },
        { dx: KC_BAR_GRIP_STEP, dy: 0 },
        { dx: 0, dy: -KC_BAR_GRIP_STEP },
        { dx: 0, dy: KC_BAR_GRIP_STEP },
      ]);
    });

    it('ignores other keys', () => {
      const { part, host } = setup();

      part<HTMLElement>('.kc-bar-grip').dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));

      expect(host.moved).not.toHaveBeenCalled();
      expect(host.reset).not.toHaveBeenCalled();
    });

    it('resets the position on Home and on a double click', () => {
      const { part, host } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');

      grip.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', bubbles: true }));
      grip.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));

      expect(host.reset).toHaveBeenCalledTimes(2);
    });

    it('has a label and a visually hidden hint it is described by', () => {
      const { part } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');
      const hint = part<HTMLElement>('.sr-only');

      expect(grip.getAttribute('aria-label')).toBe('Move the bar');
      expect(hint.textContent?.trim()).toBe('Drag to move the bar');
      expect(grip.getAttribute('aria-describedby')).toBe(hint.id);
      expect(hint.id).not.toBe('');
    });
  });

  describe('fold', () => {
    it('emits foldRequested', () => {
      const { part, host } = setup();

      part<HTMLButtonElement>('.kc-bar-fold').click();

      expect(host.fold).toHaveBeenCalledTimes(1);
      expect(part('.kc-bar-fold').getAttribute('aria-label')).toBe('Fold the bar away');
    });

    it('is disabled when the bar cannot fold', () => {
      const { part, host, fixture } = setup();
      host.canFold.set(false);
      fixture.detectChanges();
      const chevron = part<HTMLButtonElement>('.kc-bar-fold');

      chevron.click();

      expect(chevron.disabled).toBe(true);
      expect(host.fold).not.toHaveBeenCalled();
    });
  });

  describe('conversation toggle', () => {
    it('reflects conversationShown in aria-pressed and the label, and emits conversationToggled', () => {
      const { part, host, fixture } = setup();
      const toggle = part<HTMLButtonElement>('.kc-bar-conversation');

      expect(toggle.getAttribute('aria-pressed')).toBe('false');
      expect(toggle.getAttribute('aria-label')).toBe('Show conversation');

      host.shown.set(true);
      fixture.detectChanges();
      expect(toggle.getAttribute('aria-pressed')).toBe('true');
      expect(toggle.getAttribute('aria-label')).toBe('Hide conversation');

      toggle.click();
      expect(host.toggled).toHaveBeenCalledTimes(1);
    });
  });

  describe('escape', () => {
    const press = (target: EventTarget, key: string) => target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));

    it('counts by default only when Escape comes from inside the bar', () => {
      const { host, part } = setup();

      press(document, 'Escape');
      expect(host.escaped).not.toHaveBeenCalled();

      press(part('#field'), 'Enter');
      expect(host.escaped).not.toHaveBeenCalled();

      press(part('#field'), 'Escape');
      expect(host.escaped).toHaveBeenCalledTimes(1);
    });

    it('listens on the whole document with the document scope', () => {
      const { host, fixture } = setup();
      host.scope.set('document');
      fixture.detectChanges();

      press(document, 'Enter');
      expect(host.escaped).not.toHaveBeenCalled();

      press(document, 'Escape');
      expect(host.escaped).toHaveBeenCalledTimes(1);
    });
  });

  describe('pointer drag on the grip', () => {
    const pointer = (type: string, init: { pointerId: number; button?: number; buttons?: number; clientX?: number; clientY?: number }) => {
      const event = new MouseEvent(type, { bubbles: true, button: init.button ?? 0, buttons: init.buttons ?? 1, clientX: init.clientX ?? 0, clientY: init.clientY ?? 0 });
      Object.defineProperty(event, 'pointerId', { value: init.pointerId });
      return event;
    };
    const gripWithCapture = (part: <T extends Element>(selector: string) => T) => {
      const grip = part<HTMLElement>('.kc-bar-grip');
      const capture = vi.fn();
      grip.setPointerCapture = capture;
      return { grip, capture };
    };

    it('captures the pointer, starts the move once and reports moves and the end', () => {
      const { part, host } = setup();
      const { grip, capture } = gripWithCapture(part);

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 7 }));
      grip.dispatchEvent(pointer('mousedown', { pointerId: 7 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 7, clientX: 5, clientY: 6 }));
      grip.dispatchEvent(pointer('pointerup', { pointerId: 7, buttons: 0, clientX: 8, clientY: 9 }));

      expect(capture).toHaveBeenCalledWith(7);
      expect(host.started).toHaveBeenCalledTimes(1);
      expect(host.pointerMoved).toHaveBeenCalledWith({ pointerId: 7, clientX: 5, clientY: 6, cancelled: false });
      expect(host.pointerEnded).toHaveBeenCalledWith({ pointerId: 7, clientX: 8, clientY: 9, cancelled: false });
    });

    it('never throws when the capture fails and still drags', () => {
      const { part, host } = setup();
      const { grip } = gripWithCapture(part);
      grip.setPointerCapture = () => {
        throw new Error('no capture');
      };

      expect(() => grip.dispatchEvent(pointer('pointerdown', { pointerId: 1 }))).not.toThrow();
      grip.dispatchEvent(pointer('pointermove', { pointerId: 1 }));

      expect(host.pointerMoved).toHaveBeenCalledTimes(1);
    });

    it('ignores another pointer and a non-primary button', () => {
      const { part, host } = setup();
      const { grip } = gripWithCapture(part);

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 1, button: 2 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 1 }));
      grip.dispatchEvent(pointer('pointerdown', { pointerId: 2 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 3 }));
      grip.dispatchEvent(pointer('pointerup', { pointerId: 3, buttons: 0 }));

      expect(host.started).toHaveBeenCalledTimes(1);
      expect(host.pointerMoved).not.toHaveBeenCalled();
      expect(host.pointerEnded).not.toHaveBeenCalled();
    });

    it.each(['pointercancel', 'lostpointercapture'])('ends cancelled on %s, once', (type) => {
      const { part, host } = setup();
      const { grip } = gripWithCapture(part);

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 4 }));
      grip.dispatchEvent(pointer(type, { pointerId: 4 }));
      grip.dispatchEvent(pointer('lostpointercapture', { pointerId: 4 }));

      expect(host.pointerEnded).toHaveBeenCalledTimes(1);
      expect(host.pointerEnded.mock.calls[0][0].cancelled).toBe(true);
    });

    it('ends when a move arrives with no button pressed', () => {
      const { part, host } = setup();
      const { grip } = gripWithCapture(part);

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 4 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 4, buttons: 0 }));

      expect(host.pointerMoved).not.toHaveBeenCalled();
      expect(host.pointerEnded).toHaveBeenCalledTimes(1);
    });
  });

  it('exposes the row element for the app', () => {
    const { host, part } = setup();

    expect(host.bar().rowElement()).toBe(part('[role="group"]'));
  });

  it('draws no microphone and no send command yet', () => {
    const { root } = setup();

    expect(root.querySelector('.kc-bar-microphone, .kc-bar-send')).toBeNull();
  });
});
