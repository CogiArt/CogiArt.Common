// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, computed, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KcBarDockComponent } from '../../bar/dock/kc-bar-dock.component';
import { KcBarDockContentDirective } from '../../bar/dock/kc-bar-dock-content.directive';
import { KcBarFieldDirective } from '../../bar/field/kc-bar-field.directive';
import { KcBarForeignInsertion } from '../../bar/field/kc-bar-foreign-insertion.interface';
import { KcBarComponent } from '../../bar/kc-bar.component';
import { KcBarSubmission } from '../../bar/kc-bar-submission.interface';
import { KcBarRun } from '../../bar/provenance/kc-bar-run.interface';
import { beforeInput, inputEvent, pasteEvent } from '../../bar/testing/input-events.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation } from '../../testing/kc-translation.testing';
import { KcFrameBarState } from '../../bar/remote/kc-frame-bar.interface';
import { KcFrameAction } from '../outside/kc-frame-contract';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from '../outside/kc-frame-outside.token';
import { KcOuterBarComponent } from './kc-outer-bar.component';
import { kcRemoteSpeech } from './kc-remote-speech';
import type { SpeechInputController } from '../../speech/input/speech-input.controller';

/** The other side of one app: what it was told last, and how the frame speaks to it. */
class FakeFrame {
  readonly state = signal<KcFrameBarState | null>(null);
  act: (action: KcFrameAction) => void = () => undefined;
  readonly outside = {
    bar: (state: object | null) => this.state.set(state as KcFrameBarState | null),
    onAction: (handler: (action: KcFrameAction) => void) => {
      this.act = handler;
      return () => undefined;
    },
  } as unknown as KcFrameOutside;
}

/** The frame side and the name the next app is created with. */
let next: { side: FakeFrame; name: string };

const words = (runs: readonly KcBarRun[]) => runs.map((run) => [run.origin, run.text] as const);

@Component({
  providers: [{ provide: KC_FRAME_OUTSIDE, useFactory: () => next.side.outside }],
  imports: [KcBarDockComponent, KcBarDockContentDirective, KcBarComponent, KcBarFieldDirective],
  template: `@if (built()) { <kc-bar-dock role="conduct" roleName="r">
    <kc-bar *kcBarDockContent role="conduct" roleName="r" [remote]="true" [speech]="speech()" [canSend]="canSend()" [content]="content()" [multiline]="true" (contentCommand)="removed.push($event.key)" (submitted)="send($event)" (remoteFiles)="dropped.push($event)">
      <label for="f-{{ name }}">Ask {{ name }}</label>
      <textarea id="f-{{ name }}" [value]="draft()" [kcBarField]="draft()" kcBarForeign="divert" [disabled]="busy()" [kcBarTalk]="talks()" (talkStart)="ownTalks = ownTalks + 1" (remoteInput)="typedThere = typedThere + 1" (textChange)="draft.set($event.text)" (foreignDiverted)="take($event)"></textarea>
    </kc-bar>
  </kc-bar-dock> }`,
})
class AppComponent {
  readonly name = next.name;
  readonly draft = signal('');
  readonly busy = signal(false);
  readonly modifierSends = signal(false);
  readonly acceptsFiles = signal(false);
  readonly built = signal(true);
  readonly dropped: (readonly File[])[] = [];
  typedThere = 0;
  readonly talks = signal(false);
  ownTalks = 0;
  readonly speech = signal<SpeechInputController | null>(null);
  readonly blocks = signal<readonly string[]>([]);
  readonly sent: KcBarSubmission[] = [];

  send(submission: KcBarSubmission): void {
    this.sent.push(submission);
    this.message.push(...words(submission.runs));
  }
  readonly removed: string[] = [];
  readonly canSend = computed(() => this.draft() !== '' || this.blocks().length > 0);
  readonly content = computed(() => ({ field: { modifierSends: this.modifierSends(), acceptsFiles: this.acceptsFiles() }, items: this.blocks().map((text, index) => ({ key: String(index), kind: 'pasted' as const, text })) }));

  readonly message: (readonly [string, string])[] = [];

  take(insertion: KcBarForeignInsertion): void {
    this.message.push(...words(insertion.beforeRuns), ['pasted', insertion.inserted]);
    this.blocks.update((blocks) => [...blocks, insertion.inserted]);
    this.draft.set(insertion.after);
  }
}

describe('a bar the frame draws for the app in front', () => {
  let frame: ComponentFixture<KcOuterBarComponent>;
  const apps: { side: FakeFrame; fixture: ComponentFixture<AppComponent> }[] = [];
  let front = 0;

  const settle = async (): Promise<void> => {
    for (let round = 0; round < 3; round++) {
      apps.forEach((app) => app.fixture.detectChanges());
      TestBed.tick();
      await Promise.resolve();
      show_();
    }
  };
  const show_ = (state = apps[front].side.state()): void => {
    frame.componentRef.setInput('app', String(front));
    frame.componentRef.setInput('state', state);
    frame.detectChanges();
  };
  const app = () => apps[0].fixture.componentInstance;
  const field = (): HTMLTextAreaElement => (frame.nativeElement as HTMLElement).querySelector('textarea')!;
  const type = async (text: string): Promise<void> => {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value += text;
    field().dispatchEvent(inputEvent('insertText', text));
    await settle();
  };
  const press = async (): Promise<void> => {
    field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', cancelable: true }));
    await settle();
  };
  const show = async (index: number): Promise<void> => {
    front = index;
    await settle();
  };

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: [kcTestConfig(), kcTestTranslation()] });
    apps.length = 0;
    front = 0;
    for (const name of ['a', 'b']) {
      const side = new FakeFrame();
      next = { side, name };
      const fixture = TestBed.createComponent(AppComponent);
      fixture.detectChanges();
      apps.push({ side, fixture });
    }
    frame = TestBed.createComponent(KcOuterBarComponent);
    frame.componentInstance.asked.subscribe((command) => apps[front].side.act({ type: 'bar', command }));
    await settle();
  });

  it('marks the app’s own bar as drawn elsewhere and labels its field as the app does', async () => {
    const own = (apps[0].fixture.nativeElement as HTMLElement).querySelector('kc-bar')!;

    expect(own.classList).toContain('kc-bar-remote');
    expect(field().getAttribute('aria-label')).toBe('Ask a');
  });

  it('keeps what was typed with the app it was typed for, over a change of app and back', async () => {
    await type('for a');
    await show(1);
    expect(field().value).toBe('');
    await type('for b');
    await show(0);

    expect(field().value).toBe('for a');
    expect([apps[0].fixture.componentInstance.draft(), apps[1].fixture.componentInstance.draft()]).toEqual(['for a', 'for b']);
  });

  it('lets words that arrive for the app left behind stay with that app', async () => {
    await show(1);
    // What the app's own recording, finished because the app left the front, does: it writes into the app's field.
    apps[0].fixture.componentInstance.draft.set('spoken before the change');
    await settle();

    expect(field().value).toBe('');
    await show(0);
    expect(field().value).toBe('spoken before the change');
  });

  it('keeps pasted text foreign from the field to what the app sends', async () => {
    await type('my words ');
    field().dispatchEvent(pasteEvent('from elsewhere'));
    await settle();

    expect(apps[0].fixture.componentInstance.blocks()).toEqual(['from elsewhere']);
    await type('after it');
    await press();

    expect(apps[0].fixture.componentInstance.message).toEqual([
      ['Typed', 'my words '],
      ['pasted', 'from elsewhere'],
      ['Typed', 'after it'],
    ]);
  });

  it('keeps the origin of every word it did not take apart', async () => {
    apps[0].fixture.componentInstance.draft.set('set by the program');
    await settle();
    await type(' and typed');
    await press();

    expect(words(apps[0].fixture.componentInstance.sent[0].runs)).toEqual([
      ['Foreign', 'set by the program'],
      ['Typed', ' and typed'],
    ]);
  });

  it('draws the app’s blocks and says which one was removed', async () => {
    field().dispatchEvent(pasteEvent('one'));
    await settle();
    const rows = (frame.nativeElement as HTMLElement).querySelectorAll('.kc-bar-item');

    expect([...rows].map((row) => row.textContent!.trim())).toEqual(['one']);
  });

  it('draws nothing while no app reports a bar', async () => {
    frame.componentRef.setInput('state', null);
    frame.detectChanges();

    expect((frame.nativeElement as HTMLElement).querySelector('kc-bar')).toBeNull();
  });

  describe('holding the space bar on the page', () => {
    const speaking = { phase: 'idle', level: 0, available: true, localUnreachable: false, consentNeeded: false, choiceNeeded: false, talkMode: true, talkModeOffered: true, listening: false, uncorrected: false, messageKey: null, messageParams: {} };
    const asked: string[] = [];
    const onScreen = (element: Element, shown: boolean): void => void Object.defineProperty(element, 'checkVisibility', { value: () => shown, configurable: true });
    const hold = (type: 'keydown' | 'keyup'): void => void document.body.dispatchEvent(new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true }));

    beforeEach(() => {
      asked.length = 0;
      document.body.append(apps[0].fixture.nativeElement as HTMLElement, frame.nativeElement as HTMLElement);
      // The app's own bar is kept unseen; its field would talk as well.
      onScreen((apps[0].fixture.nativeElement as HTMLElement).querySelector('textarea')!, false);
      app().talks.set(true);
      apps[0].fixture.detectChanges();
      show_({ ...apps[0].side.state()!, speech: speaking } as KcFrameBarState);
      frame.componentInstance.asked.subscribe((command) => asked.push(command.type));
    });

    it('goes the way over the bar the frame draws', () => {
      onScreen(field(), true);

      hold('keydown');
      hold('keyup');

      expect(asked).toEqual(['draft', 'talk', 'endTalk']);
      expect(app().ownTalks).toBe(0);
    });

    it('talks to nobody while the frame hides the bar it draws', () => {
      onScreen(field(), false);

      hold('keydown');
      hold('keyup');

      expect(asked).toEqual([]);
      expect(app().ownTalks).toBe(0);
    });
  });

  it('hands the app a bar that disappeared while it recorded', () => {
    const speech = { ...kcRemoteSpeech(signal(null), () => undefined), endForHiddenBar: vi.fn() };
    app().speech.set(speech as unknown as SpeechInputController);
    apps[0].fixture.detectChanges();

    apps[0].side.act({ type: 'bar', command: { type: 'barHidden' } });

    expect(speech.endForHiddenBar).toHaveBeenCalledOnce();
  });

  it('is told by the app that a conversation runs, so that it looks for itself then too', async () => {
    const speech = { ...kcRemoteSpeech(signal(null), () => undefined), conversationRuns: signal(true) };
    app().speech.set(speech as unknown as SpeechInputController);
    await settle();

    expect(apps[0].side.state()?.speech?.conversation).toBe(true);
  });

  it('tells the app that the bar is shown again, and learns from it that it was taken for gone', async () => {
    const speech = { ...kcRemoteSpeech(signal(null), () => undefined), barUnseen: signal(true), barShown: vi.fn() };
    app().speech.set(speech as unknown as SpeechInputController);
    await settle();
    expect(apps[0].side.state()?.speech?.barUnseen).toBe(true);

    apps[0].side.act({ type: 'bar', command: { type: 'barShown' } });

    expect(speech.barShown).toHaveBeenCalled();
  });

  /** One key, without giving the app or the frame time to answer. */
  const key = (text: string): void => {
    field().dispatchEvent(beforeInput('insertText', text));
    field().value += text;
    field().dispatchEvent(inputEvent('insertText', text));
  };
  const appAnswers = async (): Promise<void> => {
    apps[0].fixture.detectChanges();
    TestBed.tick();
    await Promise.resolve();
  };

  it('keeps a key typed while the app’s answer to the key before was still on its way', async () => {
    key('a');
    await appAnswers();
    const late = apps[0].side.state();
    key('b');
    show_(late);
    TestBed.tick();

    expect(field().value).toBe('ab');
    key('c');
    await settle();

    expect([field().value, app().draft()]).toEqual(['abc', 'abc']);
  });

  it('writes nothing into the field while an input method composes', async () => {
    field().dispatchEvent(new CompositionEvent('compositionstart'));
    field().value = 'に';
    app().draft.set('from the program');
    await settle();

    expect(field().value).toBe('に');
  });

  it('gives each app a field of its own, so no undo step leads into another app’s text', async () => {
    const first = field();
    await type('for a');
    await show(1);

    expect(field()).not.toBe(first);
    await type('for b');
    await press();
    expect(apps[1].fixture.componentInstance.sent.length).toBe(1);
  });

  it('tells the app that the person typed, as its own field would', async () => {
    await type('x');

    expect(app().typedThere).toBe(1);
  });

  it('sends with Ctrl+Enter only where the app asks for it', async () => {
    const control = async (): Promise<void> => {
      field().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', ctrlKey: true, bubbles: true, cancelable: true }));
      await settle();
    };
    await type('words');
    await control();
    expect(app().sent.length).toBe(0);

    app().modifierSends.set(true);
    await settle();
    await control();

    expect(app().sent.length).toBe(1);
  });

  it('takes the cursor back into the field once it may be written again after sending', async () => {
    document.body.append(frame.nativeElement);
    field().focus();
    await type('words');
    await press();
    app().busy.set(true);
    await settle();
    field().blur();
    app().busy.set(false);
    await settle();

    expect(document.activeElement).toBe(field());
    (frame.nativeElement as HTMLElement).remove();
  });

  const drop = (types: readonly string[], files: readonly File[]): { drop: Event; over: Event; effect: () => string } => {
    const dataTransfer = { types, files, dropEffect: 'none', getData: () => '' };
    const event = (name: string): Event => {
      const made = new Event(name, { bubbles: true, cancelable: true });
      Object.defineProperty(made, 'dataTransfer', { value: dataTransfer });
      field().dispatchEvent(made);
      return made;
    };
    return { over: event('dragover'), drop: event('drop'), effect: () => dataTransfer.dropEffect };
  };

  it('hands files dropped on the field to an app that takes them', async () => {
    const file = new File(['abc'], 'offer.pdf');
    app().acceptsFiles.set(true);
    await settle();

    const dropped = drop(['Files'], [file]);
    await settle();

    expect([dropped.over.defaultPrevented, dropped.drop.defaultPrevented, dropped.effect()]).toEqual([true, true, 'copy']);
    expect(app().dropped).toEqual([[file]]);
  });

  it('refuses a file where the app takes none, and leaves a drop that carries text as before', async () => {
    const file = new File(['abc'], 'offer.pdf');

    const refused = drop(['Files'], [file]);
    app().acceptsFiles.set(true);
    await settle();
    drop(['Files', 'text/plain'], [file]);
    await settle();

    expect([refused.drop.defaultPrevented, refused.effect()]).toEqual([true, 'none']);
    expect(app().dropped).toEqual([]);
  });

  it('marks itself while a file the app takes is dragged over it, and no longer after it left or was dropped', async () => {
    const bar = () => (frame.nativeElement as HTMLElement).classList;
    const drag = (name: string, types: readonly string[] = ['Files'], to: EventTarget | null = null): void => {
      const made = new Event(name, { bubbles: true, cancelable: true });
      Object.defineProperties(made, { dataTransfer: { value: { types, files: [], dropEffect: 'none', getData: () => '' } }, relatedTarget: { value: to } });
      field().dispatchEvent(made);
      frame.detectChanges();
    };
    drag('dragover');
    expect(bar()).not.toContain('kc-outer-bar-dragging');
    app().acceptsFiles.set(true);
    await settle();

    drag('dragover');
    expect(bar()).toContain('kc-outer-bar-dragging');
    drag('dragleave', ['Files'], field().parentElement);
    expect(bar()).toContain('kc-outer-bar-dragging');
    drag('dragleave');
    expect(bar()).not.toContain('kc-outer-bar-dragging');
    drag('dragover');
    drag('drop');
    expect(bar()).not.toContain('kc-outer-bar-dragging');
  });

  it('shows what the app holds after it built its bar anew, although the new one has taken up nothing yet', async () => {
    await type('typed before');
    app().built.set(false);
    apps[0].fixture.detectChanges();
    app().draft.set('held by the new page');
    app().built.set(true);
    for (let round = 0; round < 3; round++) {
      apps[0].fixture.detectChanges();
      TestBed.tick();
      await Promise.resolve();
    }
    await settle();

    expect(field().value).toBe('held by the new page');
    await type('!');
    expect(app().draft()).toBe('held by the new page!');
  });

  it('offers the chat window’s button only where there is one, and says whether it is open', async () => {
    const button = (): HTMLButtonElement | null => (frame.nativeElement as HTMLElement).querySelector('.kc-bar-conversation');
    expect(button()).toBeNull();
    let toggled = 0;
    frame.componentInstance.conversationToggled.subscribe(() => toggled++);

    frame.componentRef.setInput('conversation', false);
    await settle();
    expect(button()!.getAttribute('aria-expanded') ?? button()!.getAttribute('aria-pressed')).toBe('false');
    button()!.click();
    frame.componentRef.setInput('conversation', true);
    await settle();

    expect(toggled).toBe(1);
    expect(button()!.getAttribute('aria-expanded') ?? button()!.getAttribute('aria-pressed')).toBe('true');
  });
});
