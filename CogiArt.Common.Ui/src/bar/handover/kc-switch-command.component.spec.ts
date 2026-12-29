// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { KcShellBridgeService } from '../../core';
import { fakeShell, FakeShell } from '../../testing/fake-shell.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcBarFieldDirective } from '../field/kc-bar-field.directive';
import { KcBarSubmission } from '../kc-bar-submission.interface';
import { KcBarComponent } from '../kc-bar.component';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { beforeInput, inputEvent } from '../testing/input-events.testing';

@Component({
  selector: 'kc-switch-command-host',
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `<kc-bar role="listen" roleName="Auditus" [canSend]="canSend()" [awaitingAnswer]="awaiting()" (submitted)="sent.push($event)">
    <textarea [kcBarField]="text()" [value]="text()" (typedChange)="text.set($event)" (textChange)="text.set($event.text)"></textarea>
  </kc-bar>`,
})
class HostComponent {
  readonly text = signal('');
  readonly canSend = signal(true);
  readonly awaiting = signal(false);
  readonly sent: KcBarSubmission[] = [];
  readonly bar = viewChild.required(KcBarComponent);
}

describe('kc-bar: a text that only asks for another app', () => {
  let shell: FakeShell;
  let host: HostComponent;
  let element: HTMLTextAreaElement;

  const settle = async (milliseconds = 300): Promise<void> => {
    await vi.advanceTimersByTimeAsync(milliseconds);
    TestBed.tick();
  };
  const insert = (inputType: string, text: string): void => {
    element.setSelectionRange(element.value.length, element.value.length);
    element.dispatchEvent(beforeInput(inputType, text));
    element.value += text;
    element.dispatchEvent(inputEvent(inputType, text));
    TestBed.tick();
  };
  const enter = async (): Promise<void> => {
    element.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    element.dispatchEvent(new KeyboardEvent('keyup', { key: 'Enter', bubbles: true }));
    await settle();
  };
  const start = async (switchesRole: unknown = true, conduct = 'answers'): Promise<void> => {
    shell = fakeShell(2, true, switchesRole);
    const fakeDocument = new Proxy(document, {
      get: (target, property) => {
        if (property === 'defaultView') return shell.view;
        const value = Reflect.get(target, property, target);
        return typeof value === 'function' ? value.bind(target) : value;
      },
    });
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [kcTestConfig(), kcTestTranslation(), { provide: DOCUMENT, useValue: fakeDocument }],
    });
    TestBed.inject(KcShellBridgeService).start();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.autoDetectChanges();
    host = fixture.componentInstance;
    element = fixture.nativeElement.querySelector('textarea');
    await settle();
    const entry = (role: string, name: string, state = 'answers') => ({ role, name, state, handover: true });
    shell.post({ kc: 2, type: 'roles', self: 'listen', roles: [entry('listen', 'Auditus'), entry('write', 'Dictor'), entry('conduct', 'Ratio', conduct)] });
    await settle();
    shell.navigations.length = 0;
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('switches, sends nothing and empties the field', async () => {
    await start();
    insert('insertText', 'Ich willl zu dictus');

    await enter();

    expect(shell.navigations).toEqual(['/bar/__switch?to=write']);
    expect(host.sent).toEqual([]);
    expect(host.text()).toBe('');
    expect(element.value).toBe('');
  });

  it('switches also while the app cannot send', async () => {
    await start();
    host.canSend.set(false);
    insert('insertText', 'Dictor');

    await enter();

    expect(shell.navigations).toEqual(['/bar/__switch?to=write']);
    expect(element.value).toBe('');
  });

  it.each([
    ['the text is an order', 'Dictor, schreibe einen Brief', true, 'answers'],
    ['the named app is the own one', 'zu Auditus', true, 'answers'],
    ['the named app does not answer', 'zu Ratio', true, 'silent'],
    ['the shell cannot switch', 'zu Dictor', false, 'answers'],
  ])('sends as before when %s', async (_label, text, switchesRole, conduct) => {
    await start(switchesRole, conduct);
    insert('insertText', text);

    await enter();

    expect(shell.navigations).toEqual([]);
    expect(host.sent.map((submission) => submission.text)).toEqual([text]);
  });

  it('takes a bare app name as the answer while the app waits for one, and still switches on a move', async () => {
    await start();
    host.awaiting.set(true);
    insert('insertText', 'Dictor');
    await enter();
    expect(shell.navigations).toEqual([]);
    expect(host.sent.map((submission) => submission.text)).toEqual(['Dictor']);

    host.text.set('');
    element.value = '';
    TestBed.tick();
    insert('insertText', 'zu Dictor');
    await enter();

    expect(shell.navigations).toEqual(['/bar/__switch?to=write']);
  });

  it.each([
    [KcBarOrigin.TYPED, true],
    [KcBarOrigin.DICTATED, true],
    [KcBarOrigin.HEARD, false],
    [KcBarOrigin.FOREIGN, false],
  ])('lets a %s text switch: %s', async (origin, switches) => {
    await start();
    host.bar().takeOver([{ origin, text: 'zu Dictor' }]);
    TestBed.tick();

    await enter();

    expect(shell.navigations).toEqual(switches ? ['/bar/__switch?to=write'] : []);
    expect(host.sent).toHaveLength(switches ? 0 : 1);
  });

  it('does not let pasted text switch', async () => {
    await start();
    insert('insertFromPaste', 'zu Dictor');

    await enter();

    expect(shell.navigations).toEqual([]);
    expect(host.sent).toHaveLength(1);
  });
});
