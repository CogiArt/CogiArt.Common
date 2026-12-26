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
  let failures = 0;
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
  const recognitionFails = (): void => {
    failures++;
    phase.set('idle');
  };
  const microphone = (): SpeechInputController =>
    ({
      phase,
      transcripts,
      toggle,
      cancel: () => {
        if (phase() !== 'idle') failures++;
        phase.set('idle');
      },
      talk: () => undefined,
      endTalk: () => undefined,
      lockMicrophone: () => undefined,
      available: signal(true),
      localUnreachable: signal(false),
      consentNeeded: signal(false),
      choiceNeeded: signal(false),
      talkMode: signal(false),
      talkModeOffered: true,
      listening: signal(false),
      level: signal(0),
      messageKey: signal(null),
      messageParams: signal({}),
      failures: () => failures,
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
    failures = 0;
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

  it('offers the fourth app, never the house or a role it does not know', async () => {
    setup(fakeShell(2, true, true));
    await settle(300);
    const entry = (role: string, handover: boolean) => ({ role, name: role, state: 'answers', handover });
    shell.post({ kc: 2, type: 'roles', self: 'write', roles: [entry('write', true), entry('research', true), entry('home', true), entry('dance', true)] });

    expect(service.availableRoles()).toEqual(['write', 'research']);
    expect(service.switchableRoles()).toEqual(['write', 'research']);
  });

  it('offers nothing on a page of the house, which is no app', async () => {
    setup(fakeShell(2, true, true));
    await settle(300);
    shell.post({ kc: 2, type: 'roles', self: 'home', roles: [{ role: 'listen', name: 'Alpha', state: 'answers', handover: true }] });
    expect(TestBed.inject(KcShellBridgeService).self()).toBeNull();

    expect(service.availableRoles()).toEqual([]);
    expect(service.switchableRoles()).toEqual([]);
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

  it.each(['send', 'move'] as const)('keeps everything here and says so when recognition fails (%s)', async (mode) => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say ');
    phase.set('sending');
    const before = shell.navigations.length;

    const outcome = service.send(host.bar(), 'listen', mode);
    await settle(500);
    recognitionFails();
    await settle(500);

    await expect(outcome).resolves.toBe('speech-failed');
    expect(shell.navigations).toHaveLength(before);
    expect(service.failureKey()).toBe('bar.handover-speech-failed');
    expect(element.value).toBe('Say ');
  });

  it('counts a recognition given up while forwarding as a loss, not sending the typed part alone', async () => {
    setup();
    await settle(300);
    const speech = microphone();
    host.speech.set(speech);
    TestBed.tick();
    type('Say ');
    phase.set('sending');
    const before = shell.navigations.length;

    const outcome = service.send(host.bar(), 'listen', 'send');
    await settle(500);
    speech.cancel();
    await settle(500);

    await expect(outcome).resolves.toBe('speech-failed');
    expect(shell.navigations).toHaveLength(before);
    expect(element.value).toBe('Say ');
  });

  it('does not count giving up a microphone that has not started yet', async () => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say ');
    phase.set('starting');

    void service.send(host.bar(), 'listen', 'send');
    await settle(500);

    expect(sent().runs).toEqual([{ origin: KcBarOrigin.TYPED, text: 'Say ' }]);
  });

  it('keeps everything here when ending the recording fails at once', async () => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say ');
    toggle.mockImplementation(recognitionFails);
    phase.set('recording');
    const before = shell.navigations.length;

    await expect(service.send(host.bar(), 'listen', 'send')).resolves.toBe('speech-failed');

    expect(shell.navigations).toHaveLength(before);
    expect(element.value).toBe('Say ');
  });

  it('sends the typed part when nothing was said', async () => {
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

  it('does not let an earlier failed recording hold a later hand-over', async () => {
    setup();
    await settle(300);
    host.speech.set(microphone());
    TestBed.tick();
    type('Say ');
    recognitionFails();

    void service.send(host.bar(), 'listen', 'send');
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

  describe('switching the role', () => {
    const entry = (role: string, state = 'answers', handover = true) => ({ role, name: role.toUpperCase(), state, handover });
    const listRoles = async (self: string, roles: ReturnType<typeof entry>[]): Promise<void> => {
      shell.post({ kc: 2, type: 'roles', self, roles });
      await settle();
    };
    const start = async (switchesRole: unknown): Promise<void> => {
      setup(fakeShell(2, true, switchesRole));
      await settle(300);
      shell.navigations.length = 0;
    };
    const all = [entry('listen', 'answers', false), entry('write'), entry('conduct', 'silent')];

    it('lists every answering role, its own first, also without hand-over', async () => {
      await start(true);
      await listRoles('write', all);

      expect(service.switchableRoles()).toEqual(['write', 'listen']);
    });

    it.each([
      ['without the property', undefined],
      ['with false', false],
      ['with a text', 'true'],
    ])('lists nothing and navigates nowhere in a shell %s', async (_label, value) => {
      await start(value);
      await listRoles('write', all);

      service.switchTo('listen');

      expect(service.switchableRoles()).toEqual([]);
      expect(shell.navigations).toEqual([]);
    });

    it('lists nothing before the shell named the roles', async () => {
      await start(true);

      expect(service.switchableRoles()).toEqual([]);
    });

    it('loads the switch address for a listed role and leaves the field alone', async () => {
      await start(true);
      await listRoles('write', all);
      type('stays');

      service.switchTo('listen');

      expect(shell.navigations).toEqual(['/bar/__switch?to=listen']);
      expect(element.value).toBe('stays');
    });

    it.each([
      ['its own role', 'write'],
      ['a silent role', 'conduct'],
    ] as const)('does not load anything for %s', async (_label, role) => {
      await start(true);
      await listRoles('write', all);

      service.switchTo(role);

      expect(shell.navigations).toEqual([]);
    });

    it.each([
      ['not-front', 'bar.switch-not-front'],
      ['unavailable', 'bar.switch-unavailable'],
      ['busy', 'bar.switch-busy'],
      ['something-new', 'bar.switch-failed'],
      [undefined, 'bar.switch-failed'],
    ])('shows why the switch failed: %s', async (reason, key) => {
      await start(true);
      await listRoles('write', all);
      service.switchTo('listen');

      shell.post({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed', reason });
      await settle();

      expect(service.failureKey()).toBe(key);
      expect(service.failureDetailKey()).toBe(key + '-detail');
      expect(service.failureParams()).toEqual({ name: 'LISTEN' });
    });

    it('uses the nameless text when the role is not listed', async () => {
      await start(true);

      shell.post({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed', reason: 'busy' });
      await settle();

      expect(service.failureKey()).toBe('bar.switch-not-switched');
    });

    it('uses the nameless text for an invalid switch without a target', async () => {
      await start(true);
      await listRoles('write', all);

      shell.post({ kc: 2, type: 'switch-result', to: '', status: 'failed', reason: 'invalid' });
      await settle();

      expect(service.failureKey()).toBe('bar.switch-not-switched');
    });

    describe('in the one bar of a frame', () => {
      const ready = async (): Promise<void> => {
        const fake = fakeShell(2, true);
        fake.view['__KC_SHELL__'] = Object.freeze({ contract: 2, frame: true, oneBar: true, confirm: true });
        setup(fake);
        await settle(300);
        shell.navigations.length = 0;
        await listRoles('conduct', all);
        shell.post({ kc: 2, type: 'front', role: 'write' });
        await settle();
      };

      it('switches by the frame’s address, keeps the text where it is and hands nothing over', async () => {
        await ready();
        type('Where');

        expect(service.availableRoles()).toEqual(['write']);
        expect(service.switchableRoles()).toEqual(['write', 'listen']);
        await expect(service.pressRole(host.bar(), 'listen')).resolves.toBe('switched');

        expect(shell.navigations).toEqual(['/__shell/front?role=listen']);
        expect(element.value).toBe('Where');
      });
    });

    describe('pressRole', () => {
      const both = [entry('listen'), entry('write'), entry('conduct', 'answers', false)];
      const ready = async (switchesRole: unknown = true): Promise<void> => {
        await start(switchesRole);
        await listRoles('write', both);
      };

      it('switches when the field is empty', async () => {
        await ready();

        await expect(service.pressRole(host.bar(), 'listen')).resolves.toBe('switched');

        expect(shell.navigations).toEqual(['/bar/__switch?to=listen']);
      });

      it('moves the text when there is some', async () => {
        await ready();
        type('Where');

        const outcome = service.pressRole(host.bar(), 'listen');
        await settle();

        expect(sent()).toMatchObject({ to: 'listen', mode: 'move' });
        await answer('taken');
        await expect(outcome).resolves.toBe('taken');
        expect(element.value).toBe('');
      });

      it('switches and keeps the text for a target that takes none', async () => {
        await ready();
        type('stays');

        await expect(service.pressRole(host.bar(), 'conduct')).resolves.toBe('switched');

        expect(shell.navigations).toEqual(['/bar/__switch?to=conduct']);
        expect(element.value).toBe('stays');
      });

      it('moves a dictation that was still running when the role was pressed', async () => {
        await ready();
        host.speech.set(microphone());
        phase.set('recording');
        TestBed.tick();

        void service.pressRole(host.bar(), 'listen');
        await settle();
        transcripts.next({ text: 'spoken', origin: KcBarOrigin.DICTATED } as unknown as RecognisedSpeech);
        phase.set('idle');
        await settle();

        expect(sent()).toMatchObject({ mode: 'move' });
      });

      it.each(['', 'Say '])('neither switches nor moves through the role symbol when recognition fails (typed "%s")', async (typed) => {
        await ready();
        host.speech.set(microphone());
        TestBed.tick();
        if (typed !== '') type(typed);
        phase.set('sending');

        const outcome = service.pressRole(host.bar(), 'listen');
        await settle();
        recognitionFails();
        await settle();

        await expect(outcome).resolves.toBe('speech-failed');
        expect(shell.navigations).toEqual([]);
        expect(element.value).toBe(typed);
      });

      it('stays the old way in a shell that cannot switch', async () => {
        await ready(false);

        await expect(service.pressRole(host.bar(), 'listen')).resolves.toBe('empty');

        expect(shell.navigations).toEqual([]);
      });

      it('does nothing while a hand-over runs', async () => {
        await ready();
        type('Where');
        void service.send(host.bar(), 'listen', 'send');
        await settle();

        await expect(service.pressRole(host.bar(), 'conduct')).resolves.toBe('busy');

        expect(shell.navigations).toHaveLength(1);
      });
    });

    it('clears an earlier failure when switching again', async () => {
      await start(true);
      await listRoles('write', all);
      shell.post({ kc: 2, type: 'switch-result', to: 'listen', status: 'failed' });
      await settle();

      service.switchTo('listen');

      expect(service.failureKey()).toBeNull();
    });
  });
});
