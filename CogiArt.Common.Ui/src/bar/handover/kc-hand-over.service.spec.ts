// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { Component, signal, viewChild } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { KcShellBridgeService } from '../../core';
import { SpeechInputController } from '../../speech/input/speech-input.controller';
import { RecognisedSpeech } from '../../speech/shared/recognised-speech.interface';
import { TestPhase } from '../../speech/shared/test-phase.type';
import { FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcBarDictation } from '../kc-bar-dictation.interface';
import { KcBarComponent } from '../kc-bar.component';
import { KcBarFieldDirective } from '../field/kc-bar-field.directive';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { beforeInput, inputEvent } from '../testing/input-events.testing';
import { KcHandOverService } from './kc-hand-over.service';

@Component({
  selector: 'kc-hand-over-host',
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `<kc-bar role="write" roleName="Writer" [speech]="speech()" (dictated)="dictate($event)">
    <textarea [kcBarField]="text()" [value]="text()" (typedChange)="text.set($event)" (textChange)="text.set($event.text)"></textarea>
  </kc-bar>`,
})
class HostComponent {
  readonly text = signal('');
  readonly speech = signal<SpeechInputController | null>(null);
  readonly bar = viewChild.required(KcBarComponent);
  readonly field = viewChild.required(KcBarFieldDirective);

  dictate(dictation: KcBarDictation): void {
    const next = this.text() + dictation.text;
    this.field().adopt(next, dictation.origin);
    this.text.set(next);
  }
}

describe('KcHandOverService', () => {
  let shell: FakeShell;
  let service: KcHandOverService;
  let host: HostComponent;
  let element: HTMLTextAreaElement;
  let phase: ReturnType<typeof signal<TestPhase>>;
  let transcripts: Subject<RecognisedSpeech>;
  let toggle: ReturnType<typeof vi.fn>;

  const settle = async (milliseconds = 10): Promise<void> => {
    await vi.advanceTimersByTimeAsync(milliseconds);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  };
  const type = (text: string): void => {
    element.setSelectionRange(element.value.length, element.value.length);
    element.dispatchEvent(beforeInput('insertText', text));
    element.value += text;
    element.dispatchEvent(inputEvent('insertText', text));
    TestBed.tick();
  };
  const sent = (): { id: string; to: string; mode: string; runs: { origin: string; text: string }[] } => {
    const address = shell.navigations.at(-1) as string;
    expect(address.startsWith('/bar/__handover#')).toBe(true);
    return JSON.parse(decodeURIComponent(address.slice(address.indexOf('#') + 1)));
  };
  const answer = async (status: 'taken' | 'refused', reason?: string, id: string = sent().id): Promise<void> => {
    shell.post({ kc: 2, type: 'handover-result', id, status, reason });
    await settle();
  };
  const microphone = (): SpeechInputController =>
    ({
      phase,
      transcripts,
      toggle,
      cancel: () => phase.set('idle'),
      talk: () => undefined,
      endTalk: () => undefined,
      available: signal(true),
      localUnreachable: signal(false),
      talkMode: signal(false),
      talkModeOffered: true,
      listening: signal(false),
      level: signal(0),
      messageKey: signal(null),
      messageParams: signal({}),
      uncorrected: signal(false),
    }) as unknown as SpeechInputController;

  const setup = (fake: FakeShell = fakeShell()): void => {
    shell = fake;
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
    service = TestBed.inject(KcHandOverService);
    const fixture = TestBed.createComponent(HostComponent);
    fixture.autoDetectChanges();
    host = fixture.componentInstance;
    element = fixture.nativeElement.querySelector('textarea');
  };

  beforeEach(() => {
    vi.useFakeTimers();
    phase = signal<TestPhase>('idle');
    transcripts = new Subject<RecognisedSpeech>();
    toggle = vi.fn(() => phase.set('sending'));
  });
  afterEach(() => vi.useRealTimers());

  it.each([
    ['contract 1', () => fakeShell(1)],
    ['a plain browser', () => fakeShell(null, false)],
  ])('sends nothing with %s', async (_label, fake) => {
    setup(fake());
    type('Where');

    await expect(service.send(host.bar(), 'listen', 'send')).resolves.toBe('unsupported');
    await settle(3000);

    expect(shell.navigations).toEqual([]);
    expect(host.text()).toBe('Where');
  });

  it('hands out the runs unchanged and empties the field only after taken', async () => {
    setup();
    await settle(300);
    type('Where is ');
    host.text.set('Where is the letter');
    TestBed.tick();

    const outcome = service.send(host.bar(), 'listen', 'send');
    await settle();

    expect(sent()).toMatchObject({ to: 'listen', mode: 'send', runs: [{ origin: 'Typed', text: 'Where is ' }, { origin: 'Foreign', text: 'the letter' }] });
    expect(sent().id).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    expect(service.pending()).toBe(true);
    expect(element.value).toBe('Where is the letter');

    await answer('taken');

    await expect(outcome).resolves.toBe('taken');
    expect(element.value).toBe('');
    expect(host.text()).toBe('');
    expect(service.pending()).toBe(false);
    expect(service.failureKey()).toBeNull();
  });

  it('keeps what was typed while waiting', async () => {
    setup();
    await settle(300);
    type('one');
    const outcome = service.send(host.bar(), 'listen', 'move');
    await settle();

    type(' two');
    await answer('taken');

    await outcome;
    expect(element.value).toBe(' two');
    expect(host.field().runs()).toEqual([{ origin: 'Typed', text: ' two' }]);
  });

  it('keeps everything when the sent text is no longer at the start', async () => {
    setup();
    await settle(300);
    type('one');
    const outcome = service.send(host.bar(), 'listen', 'move');
    await settle();

    host.text.set('changed one');
    TestBed.tick();
    await answer('taken');

    await outcome;
    expect(element.value).toBe('changed one');
  });

  it('keeps the text on refusal and names the reason', async () => {
    setup();
    await settle(300);
    shell.post({ kc: 2, type: 'roles', self: 'write', roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] });
    type('hello');
    const outcome = service.send(host.bar(), 'listen', 'send');
    await settle();

    await answer('refused', 'signed-out');

    await expect(outcome).resolves.toBe('signed-out');
    expect(element.value).toBe('hello');
    expect(service.failureKey()).toBe('bar.handover-signed-out');
    expect(service.failureParams()).toEqual({ name: 'Alpha' });
    service.clearFailure();
    expect(service.failureKey()).toBeNull();
  });

  it('names an unknown reason with the general sentence and takes a name from the app', async () => {
    setup();
    await settle(300);
    type('hello');
    const outcome = service.send(host.bar(), 'listen', 'send', 'Beta');
    await settle();

    await answer('refused', 'moon-phase');

    await expect(outcome).resolves.toBe('failed');
    expect(service.failureKey()).toBe('bar.handover-failed');
    expect(service.failureParams()).toEqual({ name: 'Beta' });
  });

  it('ignores a result of another id and gives up after 25 seconds', async () => {
    setup();
    await settle(300);
    type('hello');
    const outcome = service.send(host.bar(), 'listen', 'send', 'Beta');
    await settle();
    const id = sent().id;

    await answer('taken', undefined, 'other');
    await settle(24000);
    expect(service.pending()).toBe(true);
    await settle(1100);

    await expect(outcome).resolves.toBe('timeout');
    await answer('taken', undefined, id);
    expect(element.value).toBe('hello');
    expect(service.failureKey()).toBe('bar.handover-timeout');
  });

  it('uses a new id for every attempt and hands over one at a time', async () => {
    setup();
    await settle(300);
    type('hello');
    const first = service.send(host.bar(), 'listen', 'send');
    await settle();
    const firstId = sent().id;

    await expect(service.send(host.bar(), 'listen', 'send')).resolves.toBe('busy');
    await answer('refused', 'busy');
    await first;
    void service.send(host.bar(), 'listen', 'send');
    await settle();

    expect(sent().id).not.toBe(firstId);
  });

  it('navigates nowhere with an empty or a too long text', async () => {
    setup();
    await settle(300);
    const before = shell.navigations.length;

    await expect(service.send(host.bar(), 'listen', 'move')).resolves.toBe('empty');
    host.text.set('a'.repeat(60001));
    TestBed.tick();
    await expect(service.send(host.bar(), 'listen', 'move')).resolves.toBe('too-long');

    expect(shell.navigations).toHaveLength(before);
    expect(service.failureKey()).toBe('bar.handover-too-long');
    expect(service.pending()).toBe(false);
  });

  it('ends a recording and waits for the recognised text before sending', async () => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say ');
    phase.set('recording');
    const before = shell.navigations.length;

    void service.send(host.bar(), 'listen', 'send');
    await settle(500);
    expect(toggle).toHaveBeenCalledTimes(1);
    expect(shell.navigations).toHaveLength(before);

    phase.set('idle');
    transcripts.next({ text: 'hello', beforeCleanup: null, correction: 'Skipped' } as unknown as RecognisedSpeech);
    await settle(500);

    expect(sent().runs).toEqual([{ origin: KcBarOrigin.TYPED, text: 'Say ' }, { origin: KcBarOrigin.DICTATED, text: 'hello' }]);
  });

  it('sends what is there when recognition fails', async () => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say ');
    phase.set('sending');

    void service.send(host.bar(), 'listen', 'send');
    await settle(500);
    phase.set('idle');
    await settle(500);

    expect(sent().runs).toEqual([{ origin: 'Typed', text: 'Say ' }]);
  });

  it('lists the roles a text can go to, without silent ones and without any when this app may not exchange text', async () => {
    setup();
    await settle(300);
    const entry = (role: string, state = 'answers', handover = true) => ({ role, name: role, state, handover });
    expect(service.availableRoles()).toEqual([]);

    shell.post({ kc: 2, type: 'roles', self: 'write', roles: [entry('listen'), entry('write'), entry('conduct', 'silent')] });
    expect(service.availableRoles()).toEqual(['write', 'listen']);

    shell.post({ kc: 2, type: 'roles', self: 'write', roles: [entry('listen'), entry('write', 'answers', false)] });
    expect(service.availableRoles()).toEqual(['write']);
  });

  it('uses the general sentence when the other app has no known name', async () => {
    setup();
    await settle(300);
    type('hello');
    const outcome = service.send(host.bar(), 'listen', 'send');
    await settle();

    await answer('refused', 'busy');

    await outcome;
    expect(service.failureKey()).toBe('bar.handover-not-handed-over');
    expect(service.failureParams()).toEqual({});
  });

  it('gives up with its own reason when the recording is not recognised in time', async () => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say');
    phase.set('sending');
    const before = shell.navigations.length;

    const outcome = service.send(host.bar(), 'listen', 'send');
    await settle(30100);

    await expect(outcome).resolves.toBe('speech-timeout');
    expect(shell.navigations).toHaveLength(before);
    expect(service.failureKey()).toBe('bar.handover-speech-timeout');
    expect(element.value).toBe('Say');
  });

  it('takes over runs through the bar', async () => {
    setup();
    await settle(300);

    host.bar().takeOver([{ origin: KcBarOrigin.DICTATED, text: 'spoken' }]);
    TestBed.tick();

    expect(host.text()).toBe('spoken');
    expect(host.bar().handOut()).toEqual([{ origin: 'Dictated', text: 'spoken' }]);
  });

});
