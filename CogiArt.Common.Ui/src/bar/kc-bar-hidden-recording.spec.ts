// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, NgZone, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { KC_FRAME_OUTSIDE, KcFrameOutside } from '../frame/outside/kc-frame-outside.token';
import { kcRemoteSpeech } from '../frame/outer/kc-remote-speech';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { KC_BAR_HIDDEN_CHECK_MS } from './kc-bar.constants';
import { KcBarComponent } from './kc-bar.component';
import { KcBarFieldDirective } from './field/kc-bar-field.directive';
import { KcFrameBarState } from './remote/kc-frame-bar.interface';

type Phase = 'idle' | 'starting' | 'recording' | 'sending';

const told: string[] = [];
const state = signal<KcFrameBarState | null>(null);
const say = (phase: Phase, conversation = false, more: { listening?: boolean; barUnseen?: boolean } = {}): void =>
  state.set({ speech: { phase, available: true, talkMode: true, conversation, ...more } } as KcFrameBarState);

@Component({
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `<kc-bar role="conduct" roleName="r" [speech]="speech" [remote]="remote"><textarea kcBarField=""></textarea></kc-bar>`,
})
class HostComponent {
  remote = false;
  readonly speech = kcRemoteSpeech(state, (command) => told.push(command));
}

describe('a recording in a bar that is no longer on the screen', () => {
  let fixture: ComponentFixture<HostComponent>;
  let shown: boolean;

  const pass = async (checks: number): Promise<void> => {
    fixture.detectChanges();
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(KC_BAR_HIDDEN_CHECK_MS * checks);
  };
  const create = (outside?: Partial<KcFrameOutside>): void => {
    TestBed.configureTestingModule({
      providers: [kcTestConfig(), kcTestTranslation(), ...(outside ? [{ provide: KC_FRAME_OUTSIDE, useValue: outside }] : [])],
    });
    fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.remote = outside !== undefined;
    fixture.detectChanges();
    const bar = (fixture.nativeElement as HTMLElement).querySelector('kc-bar')!;
    Object.defineProperty(bar, 'checkVisibility', { value: () => shown });
  };

  beforeEach(() => {
    vi.useFakeTimers();
    told.length = 0;
    shown = true;
    say('idle');
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.useRealTimers();
  });

  it.each(['starting', 'recording'] as const)('ends it once, after two looks, while %s', async (phase) => {
    create();
    say(phase);
    shown = false;

    await pass(1);
    expect(told).toEqual([]);
    await pass(1);
    expect(told).toEqual(['barHidden']);
    await pass(5);
    expect(told).toEqual(['barHidden']);
  });

  it('ends a conversation once, also while no microphone is open, as while the answer comes or is read', async () => {
    create();
    say('idle', true);
    shown = false;

    await pass(5);

    expect(told).toEqual(['barHidden']);
  });

  it('lets a conversation go on while the bar is shown, and when it is gone for one look only', async () => {
    create();
    say('idle', true);
    await pass(10);
    shown = false;
    await pass(1);
    shown = true;
    await pass(10);

    expect(told).toEqual([]);
  });

  it('ends the listening for a speech interruption as well', async () => {
    create();
    say('idle', false, { listening: true });
    shown = false;

    await pass(5);

    expect(told).toEqual(['barHidden']);
  });

  it('says that the bar is shown again, once it is, to a microphone that takes it for gone', async () => {
    create();
    say('idle', false, { barUnseen: true });
    shown = false;
    await pass(5);
    expect(told.filter((command) => command === 'barShown')).toEqual([]);

    shown = true;
    await pass(1);

    expect(told).toContain('barShown');
  });

  it('looks outside the Angular zone, so that an app with zone.js gets stable while it records, and ends inside it', async () => {
    create();
    const zone = TestBed.inject(NgZone);
    const where: string[] = [];
    let place = 'app';
    const outside = zone.runOutsideAngular.bind(zone);
    const inside = zone.run.bind(zone);
    const at = <T>(name: string, work: () => T): T => {
      const before = place;
      place = name;
      try {
        return work();
      } finally {
        place = before;
      }
    };
    vi.spyOn(zone, 'runOutsideAngular').mockImplementation(<T>(work: () => T): T => outside(() => at('outside', work)));
    vi.spyOn(zone, 'run').mockImplementation((<T>(work: () => T): T => inside(() => at('inside', work))) as NgZone['run']);
    const start = globalThis.setInterval;
    vi.spyOn(globalThis, 'setInterval').mockImplementation(((work: () => void, time?: number) => {
      if (time === KC_BAR_HIDDEN_CHECK_MS) where.push(`looks ${place}`);
      return start(work, time);
    }) as typeof setInterval);
    vi.spyOn(told, 'push').mockImplementation((command) => where.push(`${command} ${place}`));
    say('recording');
    shown = false;

    await pass(2);

    expect(where).toEqual(['looks outside', 'barHidden inside']);
  });

  it('leaves it alone while the bar is on the screen', async () => {
    create();
    say('recording');

    await pass(10);

    expect(told).toEqual([]);
  });

  it('leaves it alone when the bar is gone for one look only, as while it is drawn anew', async () => {
    create();
    say('recording');
    shown = false;
    await pass(1);
    shown = true;
    await pass(1);
    shown = false;
    await pass(1);

    expect(told).toEqual([]);
  });

  it.each(['idle', 'sending'] as const)('has nothing to end while %s', async (phase) => {
    create();
    say(phase);
    shown = false;

    await pass(5);

    expect(told).toEqual([]);
  });

  it('does not end a second time what folding the bar has ended already', async () => {
    create();
    say('recording');
    shown = false;
    await pass(1);
    say('sending');

    await pass(5);

    expect(told).toEqual([]);
  });

  it('leaves the look to the bar a frame draws when it is drawn elsewhere', async () => {
    create({ bar: () => undefined, onAction: () => () => undefined });
    say('recording');
    shown = false;

    await pass(5);

    expect(told).toEqual([]);
  });
});
