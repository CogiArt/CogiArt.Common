// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal, viewChild } from '@angular/core';
import { Subject } from 'rxjs';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KcBarDictation } from './kc-bar-dictation.interface';
import { KcBarFieldDirective } from './field/kc-bar-field.directive';
import { KcBarSubmission } from './kc-bar-submission.interface';
import { beforeInput, inputEvent } from './testing/input-events.testing';
import { KcBarOrigin } from './provenance/kc-bar-origin.constants';
import { LocalUnreachableKeys } from '../speech/shared/speech-error-keys.constants';
import { SpeechInputController } from '../speech/input/speech-input.controller';
import { RecognisedSpeech } from '../speech/shared/recognised-speech.interface';
import { TestPhase } from '../speech/shared/test-phase.type';
import { KcBarAboveDirective } from './kc-bar-above.directive';
import { KcBarBelowDirective } from './kc-bar-below.directive';
import { KcBarTranscriptDirective } from './kc-bar-transcript.directive';
import { KcBarEscapeScopeName } from './kc-bar-escape-scope.type';
import { KcBarPointer } from './kc-bar-pointer.interface';
import { KcBarFieldActionsDirective } from './kc-bar-field-actions.directive';
import { KcBarMove } from './kc-bar-move.interface';
import { KcBarMoveStart } from './kc-bar-move-start.interface';
import { KcBarReplaceDirective } from './kc-bar-replace.directive';
import { KcBarRole } from './kc-bar-role.constants';
import { KcBarRoleName } from './kc-bar-role.type';
import { KcBarSegmentsDirective } from './kc-bar-segments.directive';
import { KcBarStatusDirective } from './kc-bar-status.directive';
import { KcBarTrailingDirective } from './kc-bar-trailing.directive';
import { KC_BAR_GRIP_STEP } from './kc-bar.constants';
import { KcBarComponent } from './kc-bar.component';
import { CogiArtCommonConfig } from '../core';
import { KcShellHostService } from '../core/shell/kc-shell-host.service';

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
      [showGrip]="gripShown()"
      [showFold]="foldShown()"
      [showConversation]="conversationOffered()"
      [showSend]="sendOffered()"
      [escapeScope]="scope()"
      (foldRequested)="fold()"
      (moveStarted)="started($event)"
      (movedBy)="moved($event)"
      (moveReset)="reset()"
      (moveHomeRequested)="home()"
      (moveResetRequested)="doubleClicked()"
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
  readonly gripShown = signal(true);
  readonly foldShown = signal(true);
  readonly conversationOffered = signal(true);
  readonly sendOffered = signal(true);
  readonly fold = vi.fn();
  readonly started = vi.fn<(start: KcBarMoveStart) => void>();
  readonly moved = vi.fn<(move: KcBarMove) => void>();
  readonly reset = vi.fn();
  readonly home = vi.fn();
  readonly doubleClicked = vi.fn();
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

  it('is a group labelled with the role name and the product name of the bar', () => {
    const { part } = setup();

    expect(part('[role="group"]').getAttribute('aria-label')).toBe('Ianus, role Listener');
  });

  it.each([
    ['en', 'Ianus, role Listener'],
    ['de', 'Ianus, Rolle Listener'],
    ['fr', 'Ianus, rôle Listener'],
    ['it', 'Ianus, ruolo Listener'],
  ])('names the group in %s with the same pattern as the circle', (language, expected) => {
    const { part, fixture } = setup();
    TestBed.inject(TranslateService).use(language);
    fixture.detectChanges();

    expect(part('[role="group"]').getAttribute('aria-label')).toBe(expected);
  });

  it('shows the role icon with the role name and the stripe class of the role', () => {
    const { part, host, fixture } = setup();
    const icon = part<HTMLElement>('.kc-bar-role-icon');

    expect(icon.getAttribute('title')).toBe('Listener');
    expect(icon.getAttribute('aria-label')).toBe('Listener');
    expect(icon.querySelector('kc-icon-ear svg')).not.toBeNull();
    expect(part('[role="group"]').classList).toContain('kc-bar-role-listen');

    host.role.set(KcBarRole.CONDUCT);
    fixture.detectChanges();

    expect(icon.querySelector('kc-icon-brain svg')).not.toBeNull();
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

      grip.dispatchEvent(new MouseEvent('mousedown', { button: 0, bubbles: true, clientX: 31, clientY: 47 }));
      expect(host.started).toHaveBeenCalledTimes(1);
      expect(host.started).toHaveBeenCalledWith({ clientX: 31, clientY: 47 });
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

    it.each([{ altKey: true }, { metaKey: true }, { ctrlKey: true }, { altKey: true, ctrlKey: true }])(
      'neither moves nor swallows an arrow key with %o',
      (modifiers) => {
        const { part, host } = setup();
        const grip = part<HTMLElement>('.kc-bar-grip');

        for (const key of ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown']) {
          const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...modifiers });
          grip.dispatchEvent(event);
          expect(event.defaultPrevented).toBe(false);
        }

        expect(host.moved).not.toHaveBeenCalled();
      },
    );

    it.each([{ altKey: true }, { metaKey: true }, { ctrlKey: true }])('neither resets nor swallows Home with %o', (modifiers) => {
      const { part, host } = setup();
      const event = new KeyboardEvent('keydown', { key: 'Home', bubbles: true, cancelable: true, ...modifiers });

      part<HTMLElement>('.kc-bar-grip').dispatchEvent(event);

      expect(event.defaultPrevented).toBe(false);
      expect(host.home).not.toHaveBeenCalled();
      expect(host.reset).not.toHaveBeenCalled();
    });

    it('still moves and swallows a plain arrow key, with Shift too', () => {
      const { part, host } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');
      const plain = new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true });
      const shifted = new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true, shiftKey: true });

      grip.dispatchEvent(plain);
      grip.dispatchEvent(shifted);

      expect(plain.defaultPrevented).toBe(true);
      expect(shifted.defaultPrevented).toBe(true);
      expect(host.moved).toHaveBeenCalledTimes(2);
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

    it('tells Home and a double click apart: each has its own output', () => {
      const { part, host } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');

      grip.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', bubbles: true }));
      expect(host.home).toHaveBeenCalledTimes(1);
      expect(host.doubleClicked).not.toHaveBeenCalled();

      grip.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(host.home).toHaveBeenCalledTimes(1);
      expect(host.doubleClicked).toHaveBeenCalledTimes(1);
    });

    it('keeps the deprecated moveReset firing for both, in step with the distinct outputs', () => {
      const { part, host } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');

      grip.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', bubbles: true }));
      grip.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));

      expect(host.reset).toHaveBeenCalledTimes(host.home.mock.calls.length + host.doubleClicked.mock.calls.length);
      expect(host.reset).toHaveBeenCalledTimes(2);
    });
    it('announces its keys to assistive technology with aria-keyshortcuts', () => {
      const { part } = setup();

      expect(part<HTMLElement>('.kc-bar-grip').getAttribute('aria-keyshortcuts')).toBe('ArrowLeft ArrowRight ArrowUp ArrowDown Home');
    });

    it.each([
      ['en', 'Arrow keys', 'Home'],
      ['de', 'Pfeiltasten', 'Pos1'],
      ['fr', 'flèches', 'Début'],
      ['it', 'frecce', 'Home'],
    ])('names the arrow keys and the reset key in the hint in %s', (language, arrows, home) => {
      const { part, fixture } = setup();
      TestBed.inject(TranslateService).use(language);
      fixture.detectChanges();

      const text = part<HTMLElement>('.sr-only').textContent ?? '';

      expect(text).toContain(arrows);
      expect(text).toContain(home);
    });

    it('has a label and a visually hidden hint it is described by', () => {
      const { part } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');
      const hint = part<HTMLElement>('.sr-only');

      expect(grip.getAttribute('aria-label')).toBe('Move the bar');
      expect(hint.textContent?.trim()).toBe('Drag to move the bar. Arrow keys move it, Home resets its position');
      expect(grip.getAttribute('aria-describedby')).toBe(hint.id);
      expect(hint.id).not.toBe('');
    });
  });

  describe('hidden controls', () => {
    it('shows the grip, the fold button and the conversation toggle by default', () => {
      const { part } = setup();

      expect(part('.kc-bar-grip')).not.toBeNull();
      expect(part('.kc-bar-fold')).not.toBeNull();
      expect(part('.kc-bar-conversation')).not.toBeNull();
    });

    it('does not render the grip, its hint and its handlers when showGrip is false', () => {
      const { part, host, fixture, root } = setup();
      const grip = part<HTMLElement>('.kc-bar-grip');
      host.gripShown.set(false);
      fixture.detectChanges();

      grip.dispatchEvent(new MouseEvent('mousedown', { button: 0, bubbles: true }));
      grip.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
      grip.dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', bubbles: true }));
      grip.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));

      expect(part('.kc-bar-grip')).toBeNull();
      expect(root.querySelector('.sr-only')).toBeNull();
      expect(host.started).not.toHaveBeenCalled();
      expect(host.moved).not.toHaveBeenCalled();
      expect(host.reset).not.toHaveBeenCalled();
    });

    it('does not render the fold button when showFold is false and keeps the rest', () => {
      const { part, host, fixture } = setup();
      host.foldShown.set(false);
      fixture.detectChanges();

      expect(part('.kc-bar-fold')).toBeNull();
      expect(part('.kc-bar-grip')).not.toBeNull();
      expect(part('.kc-bar-conversation')).not.toBeNull();
    });

    it('does not render the conversation toggle when showConversation is false and keeps the rest', () => {
      const { part, host, fixture } = setup();
      host.conversationOffered.set(false);
      fixture.detectChanges();

      expect(part('.kc-bar-conversation')).toBeNull();
      expect(part('.kc-bar-grip')).not.toBeNull();
      expect(part('.kc-bar-fold')).not.toBeNull();
    });

    it('does not render the send button when showSend is false', () => {
      const { part, host, fixture } = setup();
      host.sendOffered.set(false);
      fixture.detectChanges();

      expect(part('.kc-bar-send')).toBeNull();
      expect(part('.kc-bar-conversation')).not.toBeNull();
    });

    it('renders the controls again when they are switched back on', () => {
      const { part, host, fixture } = setup();
      host.gripShown.set(false);
      host.foldShown.set(false);
      host.conversationOffered.set(false);
      fixture.detectChanges();
      host.gripShown.set(true);
      host.foldShown.set(true);
      host.conversationOffered.set(true);
      fixture.detectChanges();

      part<HTMLElement>('.kc-bar-grip').dispatchEvent(new KeyboardEvent('keydown', { key: 'Home', bubbles: true }));
      expect(host.reset).toHaveBeenCalledTimes(1);
      expect(part('.kc-bar-fold')).not.toBeNull();
      expect(part('.kc-bar-conversation')).not.toBeNull();
    });
  });

  describe('fold', () => {
    it('emits foldRequested', () => {
      const { part, host } = setup();

      part<HTMLButtonElement>('.kc-bar-fold').click();

      expect(host.fold).toHaveBeenCalledTimes(1);
      expect(part('.kc-bar-fold').getAttribute('aria-label')).toBe('Fold the bar away');
    });

    it('mirrors its angle icon under right-to-left and leaves the other icons alone', () => {
      setup();
      const rules = Array.from(document.styleSheets).flatMap((sheet) => Array.from(sheet.cssRules)) as CSSStyleRule[];
      const mirrored = rules.filter((rule) => rule.selectorText?.includes(':dir(rtl)') && rule.style.transform === 'scaleX(-1)');

      expect(mirrored.map((rule) => rule.selectorText)).toEqual([expect.stringContaining('.kc-bar-fold')]);
      expect(mirrored[0].selectorText).toContain('fa-icon');
    });

    it('is expanded and controls the row of its own bar, with an id that is unique per bar', () => {
      const first = setup();
      const other = TestBed.createComponent(HostComponent);
      other.detectChanges();
      const otherRoot = other.nativeElement as HTMLElement;
      const row = first.part<HTMLElement>('[role="group"]');
      const fold = first.part<HTMLElement>('.kc-bar-fold');

      expect(fold.getAttribute('aria-expanded')).toBe('true');
      expect(row.id).not.toBe('');
      expect(fold.getAttribute('aria-controls')).toBe(row.id);
      expect(otherRoot.querySelector('[role="group"]')?.id).not.toBe(row.id);
      expect(otherRoot.querySelector('.kc-bar-fold')?.getAttribute('aria-controls')).toBe(otherRoot.querySelector('[role="group"]')?.id);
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
    it('reflects conversationShown in aria-expanded and the label, without aria-pressed, and emits conversationToggled', () => {
      const { part, host, fixture } = setup();
      const toggle = part<HTMLButtonElement>('.kc-bar-conversation');

      expect(toggle.hasAttribute('aria-pressed')).toBe(false);
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      expect(toggle.getAttribute('aria-label')).toBe('Show conversation');
      host.shown.set(true);
      fixture.detectChanges();
      expect(toggle.hasAttribute('aria-pressed')).toBe(false);
      expect(toggle.getAttribute('aria-expanded')).toBe('true');
      expect(toggle.getAttribute('aria-label')).toBe('Hide conversation');
      toggle.click();
      expect(host.toggled).toHaveBeenCalledTimes(1);
    });
  });

  describe('conversation toggle controls', () => {
    it('controls the transcript element the app projected, keeping the id the app gave it', () => {
      const { part } = setup();

      expect(part('.kc-bar-conversation').getAttribute('aria-controls')).toBe('transcript');
    });

    it('gives a transcript without an id a generated one and controls it', () => {
      @Component({
        selector: 'kc-bar-no-id-host',
        imports: [KcBarComponent, KcBarTranscriptDirective],
        template: `
          <kc-bar role="listen" roleName="Listener"><div kcBarTranscript></div></kc-bar>
          <kc-bar role="listen" roleName="Listener"><div kcBarTranscript></div></kc-bar>
        `,
      })
      class NoIdHostComponent {}
      TestBed.configureTestingModule({ imports: [NoIdHostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
      useEnglish();
      const fixture = TestBed.createComponent(NoIdHostComponent);
      fixture.detectChanges();
      const root = fixture.nativeElement as HTMLElement;
      const transcripts = Array.from(root.querySelectorAll<HTMLElement>('[kcBarTranscript]'));
      const toggles = Array.from(root.querySelectorAll('.kc-bar-conversation'));

      expect(transcripts[0].id).not.toBe('');
      expect(transcripts[1].id).not.toBe(transcripts[0].id);
      expect(toggles.map((toggle) => toggle.getAttribute('aria-controls'))).toEqual(transcripts.map((element) => element.id));
    });

    it('sets no aria-controls when the app projects no transcript', () => {
      TestBed.configureTestingModule({ imports: [KcBarComponent], providers: [kcTestConfig(), kcTestTranslation()] });
      useEnglish();
      const fixture = TestBed.createComponent(KcBarComponent);
      fixture.componentRef.setInput('role', KcBarRole.WRITE);
      fixture.componentRef.setInput('roleName', 'Writer');
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).querySelector('.kc-bar-conversation')?.hasAttribute('aria-controls')).toBe(false);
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

    it.each([
      ['isComposing', { isComposing: true }],
      ['key code 229', { keyCode: 229 }],
    ])('ignores Escape during an input-method composition (%s)', (_name, init) => {
      const { host, part } = setup();

      part<HTMLElement>('#field').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, ...init }));

      expect(host.escaped).not.toHaveBeenCalled();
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

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 7, clientX: 12, clientY: 13 }));
      grip.dispatchEvent(pointer('mousedown', { pointerId: 7, clientX: 99, clientY: 99 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 7, clientX: 5, clientY: 6 }));
      grip.dispatchEvent(pointer('pointerup', { pointerId: 7, buttons: 0, clientX: 8, clientY: 9 }));

      expect(capture).toHaveBeenCalledWith(7);
      expect(host.started).toHaveBeenCalledTimes(1);
      expect(host.started).toHaveBeenCalledWith({ clientX: 12, clientY: 13 });
      expect(host.pointerMoved).toHaveBeenCalledWith({ pointerId: 7, clientX: 5, clientY: 6, cancelled: false });
      expect(host.pointerEnded).toHaveBeenCalledWith({ pointerId: 7, clientX: 8, clientY: 9, cancelled: false });
    });

    it('reports the start position of the pointerdown that began the move, with a failing capture too', () => {
      const { part, host } = setup();
      const { grip } = gripWithCapture(part);
      grip.setPointerCapture = () => {
        throw new Error('no capture');
      };

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 3, clientX: 70, clientY: 80 }));

      expect(host.started).toHaveBeenCalledWith({ clientX: 70, clientY: 80 });
    });

    it('emits no start for an arrow key: the keyboard moves through movedBy only', () => {
      const { part, host } = setup();

      part<HTMLElement>('.kc-bar-grip').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true, cancelable: true }));

      expect(host.started).not.toHaveBeenCalled();
      expect(host.moved).toHaveBeenCalledTimes(1);
    });

    it('lets a second pointer neither take over the drag nor start the move again', () => {
      const { part, host } = setup();
      const { grip, capture } = gripWithCapture(part);

      grip.dispatchEvent(pointer('pointerdown', { pointerId: 1 }));
      grip.dispatchEvent(pointer('pointerdown', { pointerId: 2 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 2, clientX: 3 }));
      grip.dispatchEvent(pointer('pointermove', { pointerId: 1, clientX: 4 }));
      grip.dispatchEvent(pointer('pointerup', { pointerId: 2, buttons: 0 }));
      grip.dispatchEvent(pointer('pointerup', { pointerId: 1, buttons: 0 }));

      expect(host.started).toHaveBeenCalledTimes(1);
      expect(capture).toHaveBeenCalledTimes(1);
      expect(host.pointerMoved).toHaveBeenCalledTimes(1);
      expect(host.pointerMoved.mock.calls[0][0].pointerId).toBe(1);
      expect(host.pointerEnded).toHaveBeenCalledTimes(1);
      expect(host.pointerEnded.mock.calls[0][0].pointerId).toBe(1);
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

  it('draws no microphone without a speech controller', () => {
    const { root } = setup();

    expect(root.querySelector('.kc-bar-microphone')).toBeNull();
  });
});

const MIC = '.kc-bar-microphone';
const METER = '[role="meter"]';
const OWN_MESSAGE = '.kc-bar-speech-message';
const LEVEL = 4;

function fakeSpeech() {
  const phase = signal<TestPhase>('idle');
  const state = {
    available: signal(true),
    phase,
    level: signal(0),
    talkMode: signal(false),
    talkModeOffered: true,
    messageKey: signal<string | null>(null),
    messageParams: signal<Readonly<Record<string, string>>>({}),
    localUnreachable: signal(false),
    consentNeeded: signal(false),
    choiceNeeded: signal(false),
    listening: signal(false),
    uncorrected: signal(false),
    transcripts: new Subject<RecognisedSpeech>(),
    lockMicrophone: vi.fn(),
    press: vi.fn(),
    follow: vi.fn(() => true),
    talk: vi.fn(),
    endTalk: vi.fn(),
    cancel: vi.fn(),
  };
  return state;
}

@Component({
  selector: 'kc-bar-speech-host',
  imports: [KcBarComponent, KcBarFieldDirective, KcBarStatusDirective],
  template: `
    <kc-bar #bar role="write" roleName="Writer" [speech]="speech()" [ownSpeechMessage]="ownMessage()" [microphoneLocked]="locked()" (microphonePressed)="micPressed()" (dictated)="dictated.push($event)" (escaped)="escaped()">
      @if (ownStatus()) {
        <p kcBarStatus id="own-status">own</p>
      }
      <input id="field" [kcBarField]="text()" [value]="text()" [kcBarTalk]="bar.holdToTalk()" (typedChange)="text.set($event)" />
    </kc-bar>
  `,
})
class SpeechHostComponent {
  readonly bar = viewChild.required<KcBarComponent>('bar');
  readonly fake = fakeSpeech();
  readonly speech = signal<SpeechInputController | null>(this.fake as unknown as SpeechInputController);
  readonly ownStatus = signal(false);
  readonly ownMessage = signal(true);
  readonly locked = signal(false);
  readonly micPressed = vi.fn();
  readonly text = signal('');
  readonly dictated: KcBarDictation[] = [];
  readonly escaped = vi.fn();
}

describe('KcBarComponent microphone', () => {
  const setup = () => {
    TestBed.configureTestingModule({ imports: [SpeechHostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(SpeechHostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const host = fixture.componentInstance;
    const settle = () => fixture.detectChanges();
    return { fixture, host, fake: host.fake, root, settle, part: <T extends Element>(selector: string) => root.querySelector(selector) as T | null };
  };

  const escape = () => document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

  afterEach(() => {
    document.body.replaceChildren();
    TestBed.resetTestingModule();
  });

  it('presses the speech controller when the icon is clicked and names it', () => {
    const { part, fake } = setup();
    const mic = part<HTMLButtonElement>(MIC)!;

    expect(mic.getAttribute('aria-label')).toBe('Talk mode off');
    mic.click();

    expect(fake.press).toHaveBeenCalledTimes(1);
  });

  describe('microphonePressed', () => {
    it('emits on every click of the microphone button, which is also what Enter and Space on the button do, and keeps the class', () => {
      const { part, host } = setup();
      const mic = part<HTMLButtonElement>('button.kc-bar-microphone')!;

      mic.click();
      mic.click();

      expect(host.micPressed).toHaveBeenCalledTimes(2);
    });

    it('emits after the speech controller was pressed', () => {
      const { part, host, fake } = setup();
      const order: string[] = [];
      fake.press.mockImplementation(() => order.push('press'));
      host.micPressed.mockImplementation(() => order.push('output'));

      part<HTMLButtonElement>(MIC)!.click();

      expect(order).toEqual(['press', 'output']);
    });

    it('does not emit while the microphone is locked', () => {
      const { part, host, settle } = setup();
      host.locked.set(true);
      settle();

      part<HTMLButtonElement>(MIC)!.click();

      expect(host.micPressed).not.toHaveBeenCalled();
    });

    it('does not emit for the space bar hold-to-talk or a click elsewhere in the bar', () => {
      const { part, host, fake, settle } = setup();
      fake.talkMode.set(true);
      settle();

      document.getElementById('field')!.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true }));
      part<HTMLButtonElement>('.kc-bar-send')!.click();

      expect(host.micPressed).not.toHaveBeenCalled();
    });
  });

  describe('microphoneLocked', () => {
    it('tells the speech controller, so no speech interruption listens while locked', () => {
      const { host, fake, settle } = setup();
      host.locked.set(true);
      settle();

      expect(fake.lockMicrophone).toHaveBeenLastCalledWith(true);
    });

    it('is unlocked by default: the icon is not marked disabled and a click presses', () => {
      const { part, fake } = setup();

      expect(part(MIC)!.getAttribute('aria-disabled')).not.toBe('true');
      part<HTMLButtonElement>(MIC)!.click();

      expect(fake.press).toHaveBeenCalledTimes(1);
    });

    it('marks the icon aria-disabled and never presses on a click, Enter or Space while locked', () => {
      const { part, host, fake, settle } = setup();
      host.locked.set(true);
      settle();
      const mic = part<HTMLButtonElement>(MIC)!;

      mic.click();
      mic.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
      mic.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true, cancelable: true }));

      expect(mic.getAttribute('aria-disabled')).toBe('true');
      expect(fake.press).not.toHaveBeenCalled();
    });

    it('presses again once unlocked', () => {
      const { part, host, fake, settle } = setup();
      host.locked.set(true);
      settle();
      host.locked.set(false);
      settle();

      part<HTMLButtonElement>(MIC)!.click();

      expect(fake.press).toHaveBeenCalledTimes(1);
      expect(part(MIC)!.getAttribute('aria-disabled')).not.toBe('true');
    });

    it('keeps a recording stoppable by Escape while locked', () => {
      const { host, fake, settle } = setup();
      fake.phase.set('recording');
      host.locked.set(true);
      settle();

      document.getElementById('field')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

      expect(fake.cancel).toHaveBeenCalled();
    });

    it('lets a click on the microphone end a recording that was running when it was locked', () => {
      const { part, host, fake, settle } = setup();
      fake.phase.set('recording');
      host.locked.set(true);
      settle();
      const mic = part<HTMLButtonElement>(MIC)!;

      expect(mic.getAttribute('aria-disabled')).not.toBe('true');
      mic.click();

      expect(fake.press).toHaveBeenCalledTimes(1);
      expect(host.micPressed).not.toHaveBeenCalled();
    });
  });

  it('shows the pressed state and the stop label while recording and while the talk mode is on', () => {
    const { part, fake, settle } = setup();

    fake.talkMode.set(true);
    settle();
    expect(part(MIC)!.getAttribute('aria-pressed')).toBe('true');
    expect(part(MIC)!.getAttribute('aria-label')).toBe('Talk mode on');

    fake.phase.set('recording');
    settle();
    expect(part(MIC)!.getAttribute('aria-label')).toBe('Stop recording');
  });

  it.each([
    ['starting', 'Starting the microphone'],
    ['sending', 'Recognising speech'],
  ] as const)('shows a spinner, aria-busy and a label while the phase is %s (label: %s)', (phase, label) => {
    const { part, fake, settle } = setup();
    expect(part(MIC)!.getAttribute('aria-busy')).not.toBe('true');
    expect(part(MIC + ' .fa-spin')).toBeNull();

    fake.phase.set(phase);
    settle();

    expect(part(MIC)!.getAttribute('aria-busy')).toBe('true');
    expect(part(MIC)!.getAttribute('aria-label')).toBe(label);
    expect(part(MIC + ' .fa-spin')).not.toBeNull();
    expect(part(METER)).toBeNull();

    fake.phase.set('idle');
    settle();
    expect(part(MIC)!.getAttribute('aria-busy')).not.toBe('true');
    expect(part(MIC + ' .fa-spin')).toBeNull();
  });

  it('shows the listening state of the barge-in with its own label and the active tone, without a spinner', () => {
    const { part, fake, settle } = setup();

    fake.listening.set(true);
    settle();

    expect(part(MIC)!.getAttribute('aria-label')).toBe('Listening for an interruption');
    expect(part(MIC)!.classList.contains('tone-active')).toBe(true);
    expect(part(MIC)!.getAttribute('aria-busy')).not.toBe('true');
    expect(part(MIC + ' .fa-spin')).toBeNull();

    fake.listening.set(false);
    settle();
    expect(part(MIC)!.getAttribute('aria-label')).toBe('Talk mode off');
    expect(part(MIC)!.classList.contains('tone-active')).toBe(false);
  });

  it('lets a recording win over the listening mark and a spinner win over it too', () => {
    const { part, fake, settle } = setup();
    fake.listening.set(true);

    fake.phase.set('recording');
    settle();
    expect(part(MIC)!.getAttribute('aria-label')).toBe('Stop recording');

    fake.phase.set('sending');
    settle();
    expect(part(MIC)!.getAttribute('aria-label')).toBe('Recognising speech');
  });

  it('draws the level meter only while recording and takes the value from the speech level', () => {
    const { part, fake, settle } = setup();
    expect(part(METER)).toBeNull();

    fake.phase.set('recording');
    fake.level.set(LEVEL);
    settle();
    const meter = part(METER)!;

    expect(meter.getAttribute('aria-valuenow')).toBe(String(LEVEL));
    expect(meter.getAttribute('aria-valuemin')).toBe('0');
    expect(meter.getAttribute('aria-valuemax')).not.toBeNull();
    expect(meter.getAttribute('aria-label')).toBe('Microphone level');

    fake.phase.set('idle');
    settle();
    expect(part(METER)).toBeNull();
  });

  it('draws the speech message and the uncorrected mark in the row', () => {
    const { part, fake, settle, root } = setup();
    fake.messageKey.set('bar.microphone-stop');
    fake.uncorrected.set(true);
    settle();

    expect(part(OWN_MESSAGE)).not.toBeNull();
    expect(root.textContent).toContain('Not corrected');
  });

  describe('unreachable local speech service', () => {
    const HINT = '.kc-bar-speech-hint';
    const OPEN = 'kc-bar-speech-hint-open';
    const unreachable = () => {
      const context = setup();
      context.fake.available.set(false);
      context.fake.messageKey.set(LocalUnreachableKeys.CHOOSE_MODEL);
      context.fake.localUnreachable.set(true);
      context.settle();
      return context;
    };
    const fire = (element: Element, type: string) => element.dispatchEvent(new Event(type, { bubbles: type !== 'mouseenter' && type !== 'mouseleave' }));

    it('keeps the long text out of the row: no inline message, the hint sits in a closed popover', () => {
      const { part } = unreachable();

      expect(part(OWN_MESSAGE)).toBeNull();
      expect(part(HINT)).not.toBeNull();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(false);
      expect(part(HINT + ' kc-speech-local-unreachable-hint')).not.toBeNull();
    });

    it('describes the microphone by the hint', () => {
      const { part } = unreachable();

      expect(part(HINT)!.id).not.toBe('');
      expect(part(MIC)!.getAttribute('aria-describedby')).toBe(part(HINT)!.id);
    });

    it('opens on hover and closes when the pointer leaves', () => {
      const { part, settle } = unreachable();
      const wrap = part('.kc-bar-microphone-wrap')!;

      fire(wrap, 'mouseenter');
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(true);

      fire(wrap, 'mouseleave');
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(false);
    });

    it('opens on keyboard focus and closes when the focus leaves', () => {
      const { part, settle } = unreachable();
      const wrap = part('.kc-bar-microphone-wrap')!;

      fire(part(MIC)!, 'focusin');
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(true);

      fire(part(MIC)!, 'focusout');
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(false);
      expect(wrap).not.toBeNull();
    });

    it('opens on a click of the disabled microphone, closes on a second click, and never presses the speech controller', () => {
      const { part, fake, host, settle } = unreachable();

      part<HTMLButtonElement>(MIC)!.click();
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(true);

      part<HTMLButtonElement>(MIC)!.click();
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(false);
      expect(fake.press).not.toHaveBeenCalled();
      expect(host.micPressed).not.toHaveBeenCalled();
    });

    it('closes on Escape without leaving the field', () => {
      const { part, settle } = unreachable();
      fire(part('.kc-bar-microphone-wrap')!, 'mouseenter');
      settle();

      part(MIC)!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      settle();

      expect(part(HINT)!.classList.contains(OPEN)).toBe(false);
    });

    it('locks the microphone like microphoneLocked even when the status still says ready: no press, no hold-to-talk', () => {
      const { part, fake, host, settle } = unreachable();
      fake.available.set(true);
      fake.talkMode.set(true);
      settle();

      part<HTMLButtonElement>(MIC)!.click();

      expect(part(MIC)!.getAttribute('aria-disabled')).toBe('true');
      expect(fake.press).not.toHaveBeenCalled();
      expect(host.bar().holdToTalk()).toBe(false);
    });

    it('closes a clicked-open popover on a click outside the microphone', () => {
      const { part, settle } = unreachable();
      part<HTMLButtonElement>(MIC)!.click();
      settle();
      expect(part(HINT)!.classList.contains(OPEN)).toBe(true);

      document.body.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      settle();

      expect(part(HINT)!.classList.contains(OPEN)).toBe(false);
    });

    it('draws no hint once the service answers again', () => {
      const { part, fake, settle } = unreachable();

      fake.localUnreachable.set(false);
      fake.available.set(true);
      fake.messageKey.set(null);
      settle();

      expect(part(HINT)).toBeNull();
      expect(part(MIC)!.getAttribute('aria-describedby')).toBeNull();
    });
  });

  it('draws no message and no hint when there is nothing to say', () => {
    const { part } = setup();

    expect(part(OWN_MESSAGE)).toBeNull();
    expect(part('kc-speech-local-unreachable-hint')).toBeNull();
    expect(part('.kc-bar-uncorrected')).toBeNull();
  });

  it('says that speech input needs the permission of the owner when the microphone is used', () => {
    const { part, fake, settle } = setup();
    fake.available.set(false);
    fake.consentNeeded.set(true);
    settle();

    (part('.kc-bar-microphone') as HTMLButtonElement).click();
    settle();

    expect(part('kc-speech-local-unreachable-hint')?.textContent).toContain('permission');
  });

  it('says on the microphone that a service has to be chosen where there is no local one', () => {
    const { part, fake, settle } = setup();
    fake.available.set(false);
    fake.choiceNeeded.set(true);
    settle();

    (part('.kc-bar-microphone') as HTMLButtonElement).click();
    settle();

    expect(part('kc-speech-local-unreachable-hint')?.textContent).toContain('local speech service');
  });

  it('keeps its own hint next to status lines the app projects', () => {
    const { part, fake, host, settle } = setup();
    fake.messageKey.set(LocalUnreachableKeys.CHOOSE_MODEL);
    fake.localUnreachable.set(true);
    settle();
    expect(part('kc-speech-local-unreachable-hint')).not.toBeNull();

    host.ownStatus.set(true);
    settle();

    expect(part('#own-status')).not.toBeNull();
    expect(part(OWN_MESSAGE)).toBeNull();
    expect(part('kc-speech-local-unreachable-hint')).not.toBeNull();
  });

  it('draws no own message and no hint when ownSpeechMessage is false, projected or not', () => {
    const { part, fake, host, settle } = setup();
    fake.messageKey.set(LocalUnreachableKeys.CHOOSE_MODEL);
    fake.localUnreachable.set(true);
    host.ownMessage.set(false);
    settle();

    expect(part(OWN_MESSAGE)).toBeNull();
    expect(part('kc-speech-local-unreachable-hint')).toBeNull();

    host.ownStatus.set(true);
    settle();

    expect(part('#own-status')).not.toBeNull();
    expect(part(OWN_MESSAGE)).toBeNull();
    expect(part('kc-speech-local-unreachable-hint')).toBeNull();
  });

  it('draws the own message again when ownSpeechMessage is switched back on', () => {
    const { part, fake, host, settle } = setup();
    fake.messageKey.set(LocalUnreachableKeys.CHOOSE_MODEL);
    host.ownMessage.set(false);
    settle();
    host.ownMessage.set(true);
    settle();

    expect(part(OWN_MESSAGE)).not.toBeNull();
  });

  it('draws the microphone while the recognition is not available, disabled and focusable', () => {
    const { part, fake, settle } = setup();
    fake.available.set(false);
    settle();

    const mic = part<HTMLButtonElement>(MIC)!;
    expect(mic).not.toBeNull();
    expect(mic.getAttribute('aria-disabled')).toBe('true');
    expect(mic.disabled).toBe(false);
    expect(mic.getAttribute('aria-label')).toBe('Speech input is not available');
  });

  it('presses nothing and emits nothing when the unavailable microphone is clicked', () => {
    const { part, fake, host, settle } = setup();
    fake.available.set(false);
    settle();

    part<HTMLButtonElement>(MIC)!.click();

    expect(fake.press).not.toHaveBeenCalled();
    expect(host.micPressed).not.toHaveBeenCalled();
  });

  it('draws no microphone without a speech controller', () => {
    const { part, host, settle } = setup();
    host.speech.set(null);
    settle();

    expect(part(MIC)).toBeNull();
  });

  it.each(['skipped', 'corrected'] as const)('announces a transcript with correction %s as Dictated and never writes the field', (correction) => {
    const { host, fake, part, settle } = setup();
    fake.transcripts.next({ text: 'hello', beforeCleanup: correction === 'corrected' ? 'helo' : null, correction });
    settle();

    expect(host.dictated).toEqual([
      { text: 'hello', origin: KcBarOrigin.DICTATED, beforeCleanup: correction === 'corrected' ? 'helo' : null },
    ]);
    expect(part<HTMLInputElement>('#field')!.value).toBe('');
    expect(host.text()).toBe('');
  });

  it('cancels a recording on Escape and emits nothing else', () => {
    const { host, fake } = setup();
    fake.phase.set('recording');

    document.getElementById('field')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(fake.cancel).toHaveBeenCalled();
    expect(host.escaped).not.toHaveBeenCalled();
  });

  it.each(['starting', 'sending'] as const)('cancels the clip on Escape in the %s phase and emits nothing else', (phase) => {
    const { host, fake } = setup();
    fake.phase.set(phase);

    document.getElementById('field')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(fake.cancel).toHaveBeenCalledTimes(1);
    expect(host.escaped).not.toHaveBeenCalled();
  });

  it('emits escaped on Escape when idle and does not cancel', () => {
    const { host, fake } = setup();

    document.getElementById('field')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(host.escaped).toHaveBeenCalledTimes(1);
    expect(fake.cancel).not.toHaveBeenCalled();
  });

  it('keeps Escape from outside the bar out of the bar scope', () => {
    const { host, fake } = setup();
    fake.phase.set('recording');

    escape();

    expect(fake.cancel).not.toHaveBeenCalled();
    expect(host.escaped).not.toHaveBeenCalled();
  });

  describe('hold-to-talk', () => {
    const key = (field: Element, type: 'keydown' | 'keyup') =>
      field.dispatchEvent(new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true }));

    it('is on only while available, in talk mode, idle', () => {
      const { host, fake, settle, fixture } = setup();
      const bar = fixture.debugElement.query((node) => node.componentInstance instanceof KcBarComponent).componentInstance as KcBarComponent;
      expect(bar.holdToTalk()).toBe(false);

      fake.talkMode.set(true);
      expect(bar.holdToTalk()).toBe(true);

      fake.phase.set('recording');
      expect(bar.holdToTalk()).toBe(false);
      fake.phase.set('idle');

      fake.available.set(false);
      expect(bar.holdToTalk()).toBe(false);
      host.speech.set(null);
      settle();
      expect(bar.holdToTalk()).toBe(false);
    });

    it('calls talk on the space bar in the empty field and endTalk on release', () => {
      const { fake, settle } = setup();
      fake.talkMode.set(true);
      settle();
      const field = document.getElementById('field')!;

      key(field, 'keydown');
      expect(fake.talk).toHaveBeenCalledTimes(1);

      key(field, 'keyup');
      expect(fake.endTalk).toHaveBeenCalledTimes(1);
    });

    it('is off while the microphone is locked, the space bar then talks nothing', () => {
      const { host, fake, settle, fixture } = setup();
      const bar = fixture.debugElement.query((node) => node.componentInstance instanceof KcBarComponent).componentInstance as KcBarComponent;
      fake.talkMode.set(true);
      expect(bar.holdToTalk()).toBe(true);

      host.locked.set(true);
      settle();
      key(document.getElementById('field')!, 'keydown');

      expect(bar.holdToTalk()).toBe(false);
      expect(fake.talk).not.toHaveBeenCalled();
    });

    it('does not talk while the talk mode is off', () => {
      const { fake } = setup();

      key(document.getElementById('field')!, 'keydown');

      expect(fake.talk).not.toHaveBeenCalled();
    });
  });
});

@Component({
  selector: 'kc-bar-send-host',
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `
    <kc-bar
      #bar
      role="write"
      roleName="Writer"
      [speech]="speech()"
      [canSend]="canSend()"
      [busy]="busy()"
      [multiline]="multiline()"
      (submitted)="submitted.push($event)"
      (stopRequested)="stopped()"
      (escaped)="escaped()"
    >
      @if (multiline()) {
        <textarea id="field" [kcBarField]="text()" [value]="text()" [kcBarTalk]="bar.holdToTalk()" (typedChange)="text.set($event)"></textarea>
      } @else {
        <input id="field" [kcBarField]="text()" [value]="text()" [kcBarTalk]="bar.holdToTalk()" (typedChange)="text.set($event)" />
      }
    </kc-bar>
  `,
})
class SendHostComponent {
  readonly fake = fakeSpeech();
  readonly speech = signal<SpeechInputController | null>(this.fake as unknown as SpeechInputController);
  readonly text = signal('');
  readonly canSend = signal(true);
  readonly busy = signal(false);
  readonly multiline = signal(false);
  readonly submitted: KcBarSubmission[] = [];
  readonly stopped = vi.fn();
  readonly escaped = vi.fn();
}

describe('KcBarComponent send and stop', () => {
  const SEND = '.kc-bar-send';
  const STOP = '.kc-bar-stop';

  const setup = (multiline = false) => {
    TestBed.configureTestingModule({ imports: [SendHostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(SendHostComponent);
    fixture.componentInstance.multiline.set(multiline);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const host = fixture.componentInstance;
    const field = document.getElementById('field') as HTMLInputElement | HTMLTextAreaElement;
    const settle = () => fixture.detectChanges();
    const type = (value: string, data: string, inputType = 'insertText') => {
      field.dispatchEvent(beforeInput(inputType, data));
      field.value = value;
      field.dispatchEvent(inputEvent(inputType, data));
      settle();
    };
    const key = (init: KeyboardEventInit) => {
      const event = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...init });
      field.dispatchEvent(event);
      settle();
      return event;
    };
    return { fixture, host, field, settle, type, key, part: <T extends Element>(selector: string) => fixture.nativeElement.querySelector(selector) as T | null };
  };

  afterEach(() => {
    document.body.replaceChildren();
    TestBed.resetTestingModule();
  });

  describe.each([
    ['one-line input', false],
    ['textarea', true],
  ])('Enter in a %s', (_label, multiline) => {
    it('sends the text and the runs and prevents the default', () => {
      const { host, type, key } = setup(multiline);
      type('hi', 'hi');

      const event = key({});

      expect(event.defaultPrevented).toBe(true);
      expect(host.submitted).toEqual([{ text: 'hi', runs: [{ origin: 'Typed', text: 'hi' }] }]);
    });

    it('treats text the tracker did not see as Foreign so the submission describes what the field shows', () => {
      const { host, field, type, key } = setup(multiline);
      type('hi', 'hi');
      field.value = 'hi there';

      key({});

      expect(host.submitted).toEqual([
        {
          text: 'hi there',
          runs: [
            { origin: 'Typed', text: 'hi' },
            { origin: 'Foreign', text: ' there' },
          ],
        },
      ]);
    });

    it('describes a field that shrank without an event', () => {
      const { host, field, type, key } = setup(multiline);
      type('ab', 'ab');
      field.value = 'a';

      key({});

      expect(host.submitted).toEqual([{ text: 'a', runs: [{ origin: 'Typed', text: 'a' }] }]);
    });

    it('sends nothing while canSend is false', () => {
      const { host, type, key, settle } = setup(multiline);
      type('hi', 'hi');
      host.canSend.set(false);
      settle();

      key({});

      expect(host.submitted).toEqual([]);
    });

    it('never sends during an input-method composition', () => {
      const { host, type, key } = setup(multiline);
      type('hi', 'hi');

      key({ isComposing: true });
      key({ keyCode: 229 });

      expect(host.submitted).toEqual([]);
    });

    it('does not send on Ctrl+Enter or Shift+Enter', () => {
      const { host, type, key } = setup(multiline);
      type('hi', 'hi');

      key({ ctrlKey: true });
      key({ shiftKey: true });

      expect(host.submitted).toEqual([]);
    });
  });

  it('carries the origins of the runs exactly as the tracker holds them', () => {
    const { host, type, key, settle } = setup();
    host.text.set('pasted ');
    settle();
    type('pasted typed', 'typed');

    key({});

    expect(host.submitted).toEqual([
      {
        text: 'pasted typed',
        runs: [
          { origin: 'Foreign', text: 'pasted ' },
          { origin: 'Typed', text: 'typed' },
        ],
      },
    ]);
  });

  it('makes Shift+Enter a Typed line break in a textarea and sends nothing', () => {
    const { host, type, key } = setup(true);
    type('a', 'a');

    const event = key({ shiftKey: true });
    type('a\n', null as unknown as string, 'insertLineBreak');
    key({});

    expect(event.defaultPrevented).toBe(false);
    expect(host.submitted).toEqual([{ text: 'a\n', runs: [{ origin: 'Typed', text: 'a\n' }] }]);
  });

  describe('multiline', () => {
    const ROW = '.kc-bar-row';

    it('is off by default: the row has no multiline class and the field row stays centred', () => {
      const { part } = setup();

      expect(part(ROW)!.classList.contains('kc-bar-row-multiline')).toBe(false);
      expect(getComputedStyle(part(ROW)!).alignItems).toBe('center');
    });

    it('marks the row and aligns the icons to the bottom edge next to a projected textarea', () => {
      const { part } = setup(true);

      expect(part(ROW)!.classList.contains('kc-bar-row-multiline')).toBe(true);
      expect(part(ROW + ' textarea#field')).not.toBeNull();
      expect(getComputedStyle(part(ROW)!).alignItems).toBe('flex-end');
    });

    it('gives the icon and the buttons the height of one field line, so they sit on the first line of a field that starts as one line', () => {
      const { part } = setup(true);

      expect(getComputedStyle(part('.kc-bar-role-icon')!).minHeight).toBe('var(--controlHeight)');
      expect(getComputedStyle(part(SEND)!).minHeight).toBe('var(--controlHeight)');
      expect(getComputedStyle(part('.kc-bar-microphone-wrap')!).minHeight).toBe('var(--controlHeight)');
    });

    it('does not touch the height of the icon and the buttons in the single-line frame', () => {
      const { part } = setup();

      expect(getComputedStyle(part('.kc-bar-role-icon')!).minHeight).toBe('');
    });

    it('keeps the microphone, the send button and the stop button in the same row as the textarea', () => {
      const { host, part, settle } = setup(true);
      const row = part(ROW)!;

      expect(row.contains(part('.kc-bar-microphone'))).toBe(true);
      expect(row.contains(part(SEND))).toBe(true);

      host.busy.set(true);
      settle();

      expect(row.contains(part(STOP))).toBe(true);
      expect(part(SEND)).toBeNull();
    });

    it('sends on Enter and inserts a Typed line break on Shift+Enter in the multiline frame', () => {
      const { host, type, key } = setup(true);
      type('a', 'a');

      const shifted = key({ shiftKey: true });
      type('a\n', null as unknown as string, 'insertLineBreak');
      const sent = key({});

      expect(shifted.defaultPrevented).toBe(false);
      expect(sent.defaultPrevented).toBe(true);
      expect(host.submitted).toEqual([{ text: 'a\n', runs: [{ origin: 'Typed', text: 'a\n' }] }]);
    });
  });

  it('disables the send button with canSend', () => {
    const { host, part, settle } = setup();

    expect(part<HTMLButtonElement>(SEND)!.disabled).toBe(false);
    host.canSend.set(false);
    settle();

    expect(part<HTMLButtonElement>(SEND)!.disabled).toBe(true);
  });

  it('sends with the button and gives the focus back to the field', () => {
    const { host, part, field, type } = setup();
    type('hi', 'hi');

    part<HTMLButtonElement>(SEND)!.click();

    expect(host.submitted.length).toBe(1);
    expect(document.activeElement).toBe(field);
  });

  it('gives the focus back to the field after Enter', () => {
    const { type, key, field } = setup();
    type('hi', 'hi');
    (document.body as HTMLElement).focus();

    key({});

    expect(document.activeElement).toBe(field);
  });

  it('does not send with a disabled button', () => {
    const { host, part, settle } = setup();
    host.canSend.set(false);
    settle();

    part<HTMLButtonElement>(SEND)!.click();

    expect(host.submitted).toEqual([]);
  });

  describe('busy', () => {
    it('swaps send for stop and emits stopRequested', () => {
      const { host, part, settle } = setup();
      host.busy.set(true);
      settle();

      expect(part(SEND)).toBeNull();
      part<HTMLButtonElement>(STOP)!.click();

      expect(host.stopped).toHaveBeenCalledTimes(1);
      expect(host.submitted).toEqual([]);
    });

    it('never cancels a send on Escape while busy: it only folds (escaped), the stop button stops', () => {
      const { host, type, settle } = setup();
      type('hi', 'hi');
      host.busy.set(true);
      settle();
      const field = document.getElementById('field') as HTMLInputElement;

      field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }));

      expect(host.escaped).toHaveBeenCalledTimes(1);
      expect(host.stopped).not.toHaveBeenCalled();
      expect(host.submitted).toEqual([]);
      expect(host.fake.cancel).not.toHaveBeenCalled();
      expect(field.value).toBe('hi');

      document.querySelector<HTMLButtonElement>(STOP)!.click();
      expect(host.stopped).toHaveBeenCalledTimes(1);
    });

    it('does not send with Enter while busy', () => {
      const { host, type, key, settle } = setup();
      type('hi', 'hi');
      host.busy.set(true);
      settle();

      key({});

      expect(host.submitted).toEqual([]);
    });

    it('turns holdToTalk off', () => {
      const { host, fixture, settle } = setup();
      const bar = fixture.debugElement.query((node) => node.componentInstance instanceof KcBarComponent).componentInstance as KcBarComponent;
      host.fake.talkMode.set(true);
      expect(bar.holdToTalk()).toBe(true);

      host.busy.set(true);
      settle();

      expect(bar.holdToTalk()).toBe(false);
    });
  });
});

@Component({
  selector: 'kc-bar-shape-host',
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `
    <kc-bar [role]="role()" roleName="Listener" [multiline]="multiline()" [roleSwitchable]="switchable()" (roleIconPressed)="pressed()">
      <textarea class="app-field" [kcBarField]="''"></textarea>
    </kc-bar>
  `,
  styles: `
    .app-field,
    .app-field:focus,
    .app-field:disabled {
      border: none;
      border-radius: 0;
      background: transparent;
      box-shadow: none;
    }
  `,
})
class ShapeHostComponent {
  readonly role = signal<KcBarRoleName>(KcBarRole.LISTEN);
  readonly multiline = signal(false);
  readonly switchable = signal(false);
  readonly pressed = vi.fn();
}

const declarationsFor = (selector: string): string =>
  Array.from(document.styleSheets)
    .flatMap((sheet) => Array.from(sheet.cssRules) as CSSStyleRule[])
    .filter((rule) => rule.selectorText?.replace(/\[_ng[^\]]*\]/g, '').includes(selector))
    .map((rule) => rule.style.cssText)
    .join(' ');

describe('KcBarComponent shape and role icon', () => {
  const setup = (language = 'en') => {
    TestBed.configureTestingModule({ imports: [ShapeHostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    useEnglish();
    TestBed.inject(TranslateService).use(language);
    const fixture = TestBed.createComponent(ShapeHostComponent);
    document.body.appendChild(fixture.nativeElement);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const part = <T extends HTMLElement>(selector: string): T => root.querySelector(selector) as T;
    return { fixture, host: fixture.componentInstance, root, part };
  };

  afterEach(() => {
    document.body.innerHTML = '';
    TestBed.resetTestingModule();
  });

  it('draws the row with a border all round in the role colour and the fixed one-line pill radius', () => {
    const { fixture, host, part } = setup();
    const row = part('.kc-bar-row');

    expect(row.classList).toContain('kc-bar-role-listen');
    expect(getComputedStyle(row).borderStyle).toBe('solid');
    expect(getComputedStyle(row).borderWidth).toBe('var(--borderWidthThick)');
    expect(declarationsFor('.kc-bar-role-listen')).toContain('border-color: var(--kcRoleStripeListen)');
    expect(getComputedStyle(row).borderRadius).toBe('var(--kcBarRadius)');

    host.multiline.set(true);
    fixture.detectChanges();

    expect(getComputedStyle(row).borderRadius).toBe('var(--kcBarRadius)');
  });

  it('styles the projected field as a pill over the reset of the app', () => {
    const { part } = setup();
    const field = part('textarea');
    const style = getComputedStyle(field);

    expect(style.borderRadius).toBe('var(--kcBarFieldRadius)');
    expect(style.backgroundColor).toBe('var(--backgroundColorWindow)');
    expect(style.borderStyle).toBe('solid');
    expect(style.borderWidth).toBe('var(--borderWidthThin)');
    expect(declarationsFor('textarea.kc-bar-field.kc-bar-field')).toContain('border-color: var(--inputBorderColor)');

    field.focus();

    expect(getComputedStyle(field).borderRadius).toBe('var(--kcBarFieldRadius)');
    expect(getComputedStyle(field).backgroundColor).toBe('var(--backgroundColorWindow)');
    expect(document.activeElement).toBe(field);
    expect(declarationsFor('textarea.kc-bar-field.kc-bar-field:focus-visible')).toContain('outline: var(--focusRingWidth) solid var(--colorFocus)');
  });

  it('keeps the role icon a plain image while the role cannot be switched', () => {
    const { part } = setup();
    const icon = part('.kc-bar-role-icon');

    expect(icon.tagName).toBe('SPAN');
    expect(icon.getAttribute('role')).toBe('img');
    expect(icon.getAttribute('tabindex')).toBeNull();
    expect(icon.getAttribute('aria-label')).toBe('Listener');
  });

  it('makes the role icon a named button that emits roleIconPressed while the role can be switched', () => {
    const { fixture, host, root, part } = setup();
    host.switchable.set(true);
    fixture.detectChanges();
    const button = part<HTMLButtonElement>('.kc-bar-role-icon');

    expect(root.querySelectorAll('.kc-bar-role-icon')).toHaveLength(1);
    expect(button.tagName).toBe('BUTTON');
    expect(button.type).toBe('button');
    expect(button.getAttribute('aria-label')).toBe('Listener, change role');
    expect(button.getAttribute('title')).toBe('Listener, change role');
    expect(button.querySelector('kc-icon-ear')).not.toBeNull();
    expect(button).toBe(part('.kc-bar-row').firstElementChild);

    button.click();

    expect(host.pressed).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['de', 'Listener, Rolle wechseln'],
    ['fr', 'Listener, changer de rôle'],
    ['it', 'Listener, cambia ruolo'],
  ])('names the role button in %s', (language, expected) => {
    const { fixture, host, part } = setup(language);
    host.switchable.set(true);
    fixture.detectChanges();

    expect(part('.kc-bar-role-icon').getAttribute('aria-label')).toBe(expected);
  });
});

describe('KcBarComponent unreachable speech service and the client shell', () => {
  const LINE = '.kc-bar-speech-line';
  const HINT = '.kc-bar-speech-hint';
  const setup = (hosted: boolean, config: Partial<CogiArtCommonConfig> = {}) => {
    TestBed.configureTestingModule({
      imports: [SpeechHostComponent],
      providers: [kcTestConfig(config), kcTestTranslation(), { provide: KcShellHostService, useValue: { isHosted: () => hosted } }],
    });
    useEnglish();
    const fixture = TestBed.createComponent(SpeechHostComponent);
    document.body.appendChild(fixture.nativeElement);
    const host = fixture.componentInstance;
    host.fake.available.set(false);
    host.fake.messageKey.set(LocalUnreachableKeys.CHOOSE_MODEL);
    host.fake.localUnreachable.set(true);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const settle = () => fixture.detectChanges();
    return { host, root, settle, part: <T extends Element>(selector: string) => root.querySelector(selector) as T | null };
  };

  afterEach(() => {
    document.body.replaceChildren();
    TestBed.resetTestingModule();
  });

  it('keeps the closed card above the bar in a browser and draws no status line', () => {
    const { part } = setup(false);

    expect(part(HINT)).not.toBeNull();
    expect(part(LINE)).toBeNull();
  });

  it('draws a status line inside the row and no card when hosted', () => {
    const { part } = setup(true);

    expect(part('.kc-bar-row > ' + LINE)).not.toBeNull();
    expect(part(HINT)).toBeNull();
  });

  it('gives the hosted line the full text as live region and as title', () => {
    const { part } = setup(true);
    const status = part<HTMLElement>(LINE + ' [role="status"]')!;

    expect(status.textContent).toMatch(/local speech service/i);
    expect(status.getAttribute('title')).toBe(status.textContent?.trim());
    expect(part(LINE)!.querySelectorAll('[role="status"]')).toHaveLength(1);
  });

  it('describes the microphone by the hosted line', () => {
    const { part } = setup(true);

    expect(part(LINE)!.id).not.toBe('');
    expect(part(MIC)!.getAttribute('aria-describedby')).toBe(part(LINE)!.id);
  });

  it('keeps the action reachable in the hosted line, outside the shortened text', () => {
    const openSpeechSettings = vi.fn();
    const { part } = setup(true, { openSpeechSettings });
    const button = part<HTMLButtonElement>(LINE + ' button')!;

    button.click();

    expect(openSpeechSettings).toHaveBeenCalledTimes(1);
    expect(button.closest('[role="status"]')).toBeNull();
    expect(button.parentElement!.closest('[title]')).toBeNull();
    expect(button.getAttribute('title')).toBe(part(LINE + ' [role="status"]')!.textContent?.trim());
  });

  it('does not swallow Escape for a card that does not exist when hosted', () => {
    const { part, host, settle } = setup(true);
    part('.kc-bar-microphone-wrap')!.dispatchEvent(new Event('mouseenter'));
    settle();

    part(MIC)!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(host.escaped).toHaveBeenCalledTimes(1);
  });

  it('shows only the button of the hosted line while the field has text', () => {
    const { part, host, settle } = setup(true, { openSpeechSettings: vi.fn() });
    const full = part<HTMLElement>(LINE + ' [role="status"]')!.textContent!.trim();

    host.text.set('a letter');
    settle();

    const status = part<HTMLElement>(LINE + ' [role="status"]')!;
    expect(status.classList).toContain('sr-only');
    expect(status.textContent?.trim()).toBe(full);
    expect(part(LINE + ' button')!.getAttribute('title')).toBe(full);
    expect(part(LINE)!.classList).toContain('kc-bar-speech-line-compact');
    host.text.set('');
    settle();
    expect(part<HTMLElement>(LINE + ' [role="status"]')!.classList).not.toContain('sr-only');
  });

  it('keeps the shortened text with a full field when there is no button to show instead', () => {
    const { part, host, settle } = setup(true);

    host.text.set('a letter');
    settle();

    expect(part<HTMLElement>(LINE + ' [role="status"]')!.classList).not.toContain('sr-only');
  });

  it('marks the hosted line that has a button, so a narrow bar can show the button alone', () => {
    const { part } = setup(true, { openSpeechSettings: vi.fn() });

    expect(part(LINE)!.classList).toContain('kc-bar-speech-line-action');
    expect(part(LINE + ' .kc-speech-unreachable-line')!.classList).toContain('kc-speech-unreachable-actionable');
  });

  it('gives everything it projects, also outside the row, the role class', () => {
    const { part } = setup(true);

    expect(part('kc-bar')!.classList).toContain('kc-bar-role-write');
  });

  it('lets the app arm the Enter guard of its field through the bar', () => {
    const { part, host } = setup(true);
    const sent = vi.fn();
    host.bar().submitted.subscribe(sent);
    const field = part<HTMLInputElement>('#field')!;
    const press = (type: string) => field.dispatchEvent(new KeyboardEvent(type, { key: 'Enter', bubbles: true, cancelable: true }));

    host.bar().awaitEnterRelease();
    press('keydown');
    expect(sent).not.toHaveBeenCalled();
    press('keyup');

    expect(sent).toHaveBeenCalledTimes(1);
  });

  it('draws no hosted line when the app draws its own message', () => {
    const { part, host, settle } = setup(true);

    host.ownMessage.set(false);
    settle();

    expect(part(LINE)).toBeNull();
    expect(part(HINT)).toBeNull();
  });
});
