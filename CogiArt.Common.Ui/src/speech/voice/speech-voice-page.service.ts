// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the voice card: the stored settings (the switch for spoken replies, the voice)
 * and the state of the voice from the app's shared SpeechOutputController, so the app's bar and the card always agree. Both load
 * when the card opens and again whenever the speech settings changed (SpeechSettingsRevisionService: the recognition card, the mute
 * of the bar, or this card saved). saveVoice changes only the switch (its own route, so it works also while the settings come
 * from a linked app) or the voice (the save route wants the engine, so the one the server holds is read right before, and nothing is sent when that fails; the address and the key stay as stored) and returns whether it worked, or the i18n key of the refusal, or that the session ended (no text then); a save
 * that worked tells the speech cards and the bar, which reloads the settings and the voice state. playSample speaks one fixed
 * sentence through the same route and queue; it must be called inside the click handler. While the speech models are being installed
 * (or will be tried again) the state of the voice is asked again quietly, so the card reaches ready by itself. Provided by the card, so the data ends
 * with it, and the voice stops when the card ends.
 * @param settings - The stored settings; null before the first answer
 * @param settingsLoading - True while the settings load
 * @param settingsErrorKey - i18n key of the error text of the last load of the settings; null when it worked
 * @param voice - The state of the voice; null while not known
 * @param voiceLoading - True while the state of the voice is asked
 * @param update - The one field to change
 * @param text - The sentence to speak
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, effect, inject, Injectable, untracked } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, distinctUntilChanged, EMPTY, map, Observable, of, repeat, switchMap, tap } from 'rxjs';
import { SpeechUseService } from '../shared/speech-use.service';
import { GENERIC_ERROR_KEY, HttpStatus, injectErrorHandledByApp, KC_WAIT, LoadedResource, statusOf, WriteResult } from '../../core';
import { SpeechOutputController } from '../output/speech-output.controller';
import { SpeechSettingsRevisionService } from '../settings/speech-settings-revision.service';
import { DataSpeechService } from '../shared/data-speech.service';
import { speechSaveErrorKey } from '../shared/speech-save-error-key.helper';
import { SPEECH_MODEL_POLL_MS, SpeechFailureKind } from '../shared/speech.constants';
import { SpeechSettings } from '../shared/speech-settings.interface';
import { VoiceStatus } from '../shared/voice-status.interface';
import { VoiceSettingsUpdate } from '../shared/voice-settings-update.interface';

@Injectable()
export class SpeechVoicePageService {
  private readonly api = inject(DataSpeechService);
  private readonly speech = inject(SpeechOutputController);
  private readonly speechUse = inject(SpeechUseService);
  private readonly revision = inject(SpeechSettingsRevisionService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly wait = inject(KC_WAIT);

  private readonly settingsResource = new LoadedResource<SpeechSettings | null>(() => this.api.settings(), null, this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;
  readonly voice = this.speech.status;
  readonly voiceLoading = this.speech.refreshing;
  readonly speaking = this.speech.speaking;
  readonly failureKey = this.speech.failureKey;

  constructor() {
    effect(() => {
      this.revision.revision();
      untracked(() => this.reload());
    });
    toObservable(this.voice)
      .pipe(
        map((status) => this.modelsPending(status)),
        distinctUntilChanged(),
        switchMap((pending) => (pending ? this.wait(SPEECH_MODEL_POLL_MS).pipe(repeat()) : EMPTY)),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.speech.refreshQuietly());
    this.destroyRef.onDestroy(() => this.speech.stop());
  }

  reload(): void {
    this.settingsResource.load();
    this.speech.refresh();
  }

  reloadQuietly(): void {
    if (this.settingsResource.loading()) this.settingsResource.load();
    else this.settingsResource.refresh();
    if (this.speech.refreshing()) this.speech.refresh();
    else this.speech.refreshQuietly();
  }

  saveVoice(update: VoiceSettingsUpdate): Observable<WriteResult> {
    if (this.settings() === null) return of<WriteResult>({ errorKey: GENERIC_ERROR_KEY, sessionEnded: false });
    const save =
      update.spokenReplies === undefined
        ? this.api.settings().pipe(switchMap(({ engine }) => this.api.updateSettings({ ...update, engine })))
        : this.api.setSpokenReplies(update.spokenReplies);
    return save.pipe(
      tap(() => {
        if (update.spokenReplies === true) this.speechUse.note();
        this.revision.changed();
      }),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        if (this.handledByApp(error)) return of<WriteResult>({ errorKey: null, sessionEnded: false, handledByApp: true });
        const status = statusOf(error);
        return of<WriteResult>({
          errorKey: speechSaveErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
          sessionEnded: status === HttpStatus.UNAUTHORIZED,
        });
      }),
    );
  }

  playSample(text: string): void {
    this.speech.sample(text);
  }

  stopSample(): void {
    this.speech.stop();
  }

  private modelsPending(status: VoiceStatus | null): boolean {
    return status?.reason === SpeechFailureKind.MODELS_INSTALLING || status?.reason === SpeechFailureKind.MODELS_INSTALL_RETRYING;
  }
}
