// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../testing/kc-translation.testing';
import { KcBarCircleComponent } from './kc-bar-circle.component';
import { KC_BAR_CIRCLE_DRAG_THRESHOLD } from './kc-bar-circle.constants';
import { KcBarPointer } from './kc-bar-pointer.interface';
import { KcBarRole } from './kc-bar-role.constants';
import { KcBarRoleName } from './kc-bar-role.type';

@Component({
  selector: 'kc-bar-circle-test-host',
  imports: [KcBarCircleComponent],
  template: `
    <kc-bar-circle
      [role]="role()"
      roleName="Regista"
      (opened)="opened()"
      (dragStarted)="dragStarted($event)"
      (dragMoved)="dragMoved($event)"
      (dragEnded)="dragEnded($event)"
    />
  `,
})
class HostComponent {
  readonly role = signal<KcBarRoleName>(KcBarRole.CONDUCT);
  readonly opened = vi.fn();
  readonly dragStarted = vi.fn<(p: KcBarPointer) => void>();
  readonly dragMoved = vi.fn<(p: KcBarPointer) => void>();
  readonly dragEnded = vi.fn<(p: KcBarPointer) => void>();
}

describe('KcBarCircleComponent', () => {
  const setup = () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const button = (fixture.nativeElement as HTMLElement).querySelector('button') as HTMLButtonElement;
    const capture = vi.fn();
    button.setPointerCapture = capture;
    return { fixture, host: fixture.componentInstance, button, capture };
  };

  const pointer = (type: string, init: { pointerId: number; button?: number; buttons?: number; clientX?: number; clientY?: number }) => {
    const event = new MouseEvent(type, { bubbles: true, button: init.button ?? 0, buttons: init.buttons ?? 1, clientX: init.clientX ?? 0, clientY: init.clientY ?? 0 });
    Object.defineProperty(event, 'pointerId', { value: init.pointerId });
    return event;
  };

  afterEach(() => TestBed.resetTestingModule());

  it('uses a drag threshold of 4 px', () => {
    expect(KC_BAR_CIRCLE_DRAG_THRESHOLD).toBe(4);
  });

  it('renders a real button with the role icon and the stripe class of the role', () => {
    const { fixture, host, button } = setup();

    expect(button.type).toBe('button');
    expect(button.classList).toContain('kc-bar-role-conduct');
    expect(button.querySelector('kc-icon-brain svg')).not.toBeNull();

    host.role.set(KcBarRole.LISTEN);
    fixture.detectChanges();
    expect(button.querySelector('kc-icon-ear svg')).not.toBeNull();
    expect(button.querySelector('kc-icon-brain')).toBeNull();

    expect(button.classList).toContain('kc-bar-role-listen');
    expect(button.classList).not.toContain('kc-bar-role-conduct');
  });

  it.each([
    ['en', 'Giano, role Regista, open the bar'],
    ['de', 'Giano, Rolle Regista, Leiste öffnen'],
    ['fr', 'Giano, rôle Regista, ouvrir la barre'],
    ['it', 'Giano, ruolo Regista, apri la barra'],
  ])('names the button in %s through the key bar.circle-open', (language, expected) => {
    const { fixture, button } = setup();
    TestBed.inject(TranslateService).use(language);
    fixture.detectChanges();

    expect(button.getAttribute('aria-label')).toBe(expected);
    expect(button.getAttribute('title')).toBe(expected);
  });

  it('opens on the click a keyboard activation (Enter or Space) of the button produces', () => {
    const { host, button } = setup();

    button.click();
    button.click();

    expect(host.opened).toHaveBeenCalledTimes(2);
  });

  it('opens on a press that moves less than the threshold and ends where it began', () => {
    const { host, button, capture } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 3, clientX: 10, clientY: 10 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 3, clientX: 11, clientY: 11 }));
    button.dispatchEvent(pointer('pointerup', { pointerId: 3, buttons: 0, clientX: 11, clientY: 11 }));
    button.click();

    expect(capture).toHaveBeenCalledWith(3);
    expect(host.opened).toHaveBeenCalledTimes(1);
    expect(host.dragStarted).not.toHaveBeenCalled();
    expect(host.dragEnded).not.toHaveBeenCalled();
  });

  it('still counts a move of exactly 4 px as a click', () => {
    const { host, button } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 1, clientX: 0, clientY: 0 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 1, clientX: KC_BAR_CIRCLE_DRAG_THRESHOLD, clientY: 0 }));
    button.dispatchEvent(pointer('pointerup', { pointerId: 1, buttons: 0, clientX: KC_BAR_CIRCLE_DRAG_THRESHOLD, clientY: 0 }));
    button.click();

    expect(host.dragStarted).not.toHaveBeenCalled();
    expect(host.opened).toHaveBeenCalledTimes(1);
  });

  it('starts a drag beyond 4 px, reports moves and the end, and does not open on release', () => {
    const { host, button } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 2, clientX: 0, clientY: 0 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 2, clientX: 5, clientY: 0 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 2, clientX: 9, clientY: 3 }));
    button.dispatchEvent(pointer('pointerup', { pointerId: 2, buttons: 0, clientX: 9, clientY: 3 }));
    button.click();

    expect(host.dragStarted).toHaveBeenCalledTimes(1);
    expect(host.dragStarted).toHaveBeenCalledWith({ pointerId: 2, clientX: 0, clientY: 0, cancelled: false });
    expect(host.dragMoved).toHaveBeenCalledTimes(2);
    expect(host.dragMoved).toHaveBeenLastCalledWith({ pointerId: 2, clientX: 9, clientY: 3, cancelled: false });
    expect(host.dragEnded).toHaveBeenCalledWith({ pointerId: 2, clientX: 9, clientY: 3, cancelled: false });
    expect(host.opened).not.toHaveBeenCalled();
  });

  it('opens again on a click after a drag', () => {
    const { host, button } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 2 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 2, clientX: 20 }));
    button.dispatchEvent(pointer('pointerup', { pointerId: 2, buttons: 0, clientX: 20 }));
    button.click();
    button.dispatchEvent(pointer('pointerdown', { pointerId: 2, clientX: 20 }));
    button.dispatchEvent(pointer('pointerup', { pointerId: 2, buttons: 0, clientX: 20 }));
    button.click();

    expect(host.opened).toHaveBeenCalledTimes(1);
  });

  it('ends a drag as cancelled on pointercancel, without opening', () => {
    const { host, button } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 5 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 5, clientX: 30 }));
    button.dispatchEvent(pointer('pointercancel', { pointerId: 5, clientX: 30 }));

    expect(host.dragEnded).toHaveBeenCalledWith({ pointerId: 5, clientX: 30, clientY: 0, cancelled: true });
    expect(host.opened).not.toHaveBeenCalled();
  });

  it('ends a drag as cancelled when the capture is lost', () => {
    const { host, button } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 5 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 5, clientX: 30 }));
    button.dispatchEvent(pointer('lostpointercapture', { pointerId: 5, clientX: 30 }));

    expect(host.dragEnded).toHaveBeenCalledTimes(1);
    expect(host.dragEnded.mock.calls[0][0].cancelled).toBe(true);
  });

  it('emits nothing when a press is cancelled before it became a drag', () => {
    const { host, button } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 5 }));
    button.dispatchEvent(pointer('pointercancel', { pointerId: 5 }));

    expect(host.dragEnded).not.toHaveBeenCalled();
    expect(host.opened).not.toHaveBeenCalled();
  });

  it('ignores a second pointer and a non-primary button', () => {
    const { host, button, capture } = setup();

    button.dispatchEvent(pointer('pointerdown', { pointerId: 1, button: 2 }));
    button.dispatchEvent(pointer('pointerdown', { pointerId: 1 }));
    button.dispatchEvent(pointer('pointerdown', { pointerId: 2 }));
    button.dispatchEvent(pointer('pointermove', { pointerId: 2, clientX: 50 }));
    button.dispatchEvent(pointer('pointerup', { pointerId: 2, buttons: 0, clientX: 50 }));

    expect(capture).toHaveBeenCalledTimes(1);
    expect(host.dragStarted).not.toHaveBeenCalled();
    expect(host.dragEnded).not.toHaveBeenCalled();

    button.dispatchEvent(pointer('pointermove', { pointerId: 1, clientX: 50 }));
    expect(host.dragStarted).toHaveBeenCalledTimes(1);
  });

  it('never throws when the capture fails and still drags', () => {
    const { host, button } = setup();
    button.setPointerCapture = () => {
      throw new Error('no capture');
    };

    expect(() => button.dispatchEvent(pointer('pointerdown', { pointerId: 1 }))).not.toThrow();
    button.dispatchEvent(pointer('pointermove', { pointerId: 1, clientX: 40 }));

    expect(host.dragStarted).toHaveBeenCalledTimes(1);
  });

  it('throws a clear error for an unknown role', () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.role.set('pilot' as KcBarRoleName);

    expect(() => fixture.detectChanges()).toThrow(/Unknown bar role "pilot"/);
  });
});
