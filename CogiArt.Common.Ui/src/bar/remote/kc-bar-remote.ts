// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The app's side of a bar the frame draws: the app's own kc-bar, kept and unseen, reports what it shows and does what is done to
 * the one the frame draws. So sending, the recording and every call to the server stay where they are without a frame.
 */
import { afterRenderEffect, DestroyRef, inject, Signal, signal, untracked } from '@angular/core';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { KcFrameBarCommand, KcFrameBarState } from './kc-frame-bar.interface';
import type { KcBarFieldDirective } from '../field/kc-bar-field.directive';
import type { KcBarComponent } from '../kc-bar.component';

export interface KcBarRemoteParts {
  readonly bar: KcBarComponent;
  readonly field: () => KcBarFieldDirective | undefined;
  readonly microphonePressed: () => void;
  readonly send: () => void;
}

let builds = 0;

export function kcBarRemote(parts: KcBarRemoteParts): Signal<boolean> {
  const outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  const active = signal(false);
  if (outside?.bar === undefined) return active.asReadonly();
  const { bar } = parts;
  const element = (): HTMLInputElement | HTMLTextAreaElement | null => bar.rowElement().querySelector('.kc-bar-field');
  const build = ++builds;
  let told = '';
  let seen = 0;
  // The field's own attributes change without any signal of the bar, for example when the app disables it.
  let watched: Element | null = null;
  const watch = new MutationObserver(() => report());

  const state = (field: KcBarFieldDirective, input: HTMLInputElement | HTMLTextAreaElement): KcFrameBarState => {
    const speech = bar.speech();
    return {
      build,
      seen,
      role: bar.role(),
      roleName: bar.roleName(),
      roleSwitchable: bar.roleSwitchable(),
      awaitingAnswer: bar.awaitingAnswer(),
      canSend: bar.canSend(),
      busy: bar.busy(),
      multiline: bar.multiline(),
      microphoneLocked: bar.microphoneLocked(),
      runs: field.runs(),
      label: input.getAttribute('aria-label') ?? input.labels?.[0]?.textContent?.trim() ?? '',
      placeholder: input.placeholder,
      maxLength: input.maxLength >= 0 ? input.maxLength : null,
      disabled: input.disabled,
      divert: field.kcBarForeign() === 'divert',
      content: bar.content(),
      speech:
        speech === null
          ? null
          : {
              phase: speech.phase(),
              level: speech.level(),
              available: speech.available(),
              localUnreachable: speech.localUnreachable(),
              consentNeeded: speech.consentNeeded(),
              choiceNeeded: speech.choiceNeeded(),
              talkMode: speech.talkMode(),
              talkModeOffered: speech.talkModeOffered,
              listening: speech.listening(),
              uncorrected: speech.uncorrected(),
              messageKey: speech.messageKey(),
              messageParams: speech.messageParams(),
              conversation: speech.conversationRuns?.() === true,
              barUnseen: speech.barUnseen?.() === true,
            },
    };
  };

  const report = (): void => {
    const field = parts.field();
    const input = element();
    if (!bar.remote() || field === undefined || input === null) return;
    field.kcBarField();
    if (watched !== input) {
      watched = input;
      watch.disconnect();
      watch.observe(input, { attributes: true, attributeFilter: ['disabled', 'placeholder', 'aria-label', 'maxlength'] });
    }
    const next = state(field, input);
    const text = JSON.stringify(next);
    if (text === told) return;
    told = text;
    active.set(true);
    untracked(() => outside.bar!(next));
  };

  const run = (command: KcFrameBarCommand): void => {
    const field = parts.field();
    if (!active() || field === undefined) return;
    if ('seq' in command) seen = command.seq;
    switch (command.type) {
      case 'draft':
        field.mirror(command.runs, command.start, command.end);
        field.remoteInput.emit();
        break;
      case 'foreign':
        field.mirror(command.insertion.afterRuns);
        field.foreignDiverted.emit(command.insertion);
        break;
      case 'files':
        bar.remoteFiles.emit(command.files);
        break;
      case 'submit':
        field.mirror(command.runs);
        parts.send();
        break;
      case 'stop':
        bar.stopRequested.emit();
        break;
      case 'roleIcon':
        bar.roleIconPressed.emit();
        break;
      case 'escape':
        bar.escaped.emit();
        break;
      case 'content':
        bar.contentCommand.emit(command.command);
        break;
      case 'microphone':
        parts.microphonePressed();
        break;
      case 'talk':
        bar.speech()?.talk();
        break;
      case 'endTalk':
        bar.speech()?.endTalk();
        break;
      case 'barShown':
        bar.speech()?.barShown?.();
        break;
      case 'barHidden':
        bar.speech()?.endForHiddenBar();
        break;
      case 'cancelTalk':
        bar.speech()?.cancel();
        break;
    }
    // Told again even when nothing the bar reads has changed, for example a field the app changed by itself.
    queueMicrotask(report);
  };

  afterRenderEffect(report);
  const stop = outside.onAction((action) => {
    if (action.type === 'bar') run(action.command as KcFrameBarCommand);
  });
  inject(DestroyRef).onDestroy(() => {
    stop();
    watch.disconnect();
    if (active()) outside.bar!(null);
  });
  return active.asReadonly();
}
