// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the section "Sprache" of the settings page: the speech settings that apply (engine, spoken replies, voice, AI correction; the
 * defaults when nothing is stored, and never an address or a key: the app knows where Klacks.Stt runs) and the state of the service from the status route. Each loads on its own, so one failure does not
 * hide the other; a failure becomes an i18n key, a 401 gives none (the sign-in page takes over). save returns whether it worked, or
 * the i18n key of the refusal (read from the status and the field the API names), or that the session ended (no text then); a
 * save that worked reloads both and tells the voice card (SpeechSettingsRevisionService), a refused one reloads nothing. While the chosen
 * recognition model is not installed yet, or any model is loading, the state is asked again quietly, so the hint goes away by itself.
 * installModels sends the owner's yes to download the named models. withStoredEngine reads the settings first and hands the change on
 * with the engine the server holds, so a card that is older than it does not switch speech back; when the read fails nothing is sent. Provided by the section component, so everything ends with the section.
 * @param settings - The stored settings; null before the first answer
 * @param settingsLoading - True while the settings load
 * @param settingsErrorKey - i18n key of the error text of the last load of the settings; null when it worked
 * @param status - The state of the speech recognition; null before the first answer
 * @param statusLoading - True while the state is asked (the service answers within five seconds)
 * @param statusErrorKey - i18n key of the error text of the last status request; null when it worked
 * @param request - The body of the save
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, map, Observable, of, repeat, switchMap, tap } from 'rxjs';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { HttpStatus, injectErrorHandledByApp, isRecoveryRestricted, KC_WAIT, LoadedResource, statusOf, WriteResult } from '../../core';
import { SPEECH_MODEL_POLL_MS, SpeechMissingModelState, SpeechModelInstallState } from '../shared/speech.constants';
import { speechSaveErrorKey } from '../shared/speech-save-error-key.helper';
import { SpeechCloudQuestion } from '../shared/speech-cloud-question.interface';
import { SpeechSettings } from '../shared/speech-settings.interface';
import { SpeechStatus } from '../shared/speech-status.interface';
import { UpdateSpeechSettingsRequest } from '../shared/update-speech-settings-request.interface';
import { DataSpeechService } from '../shared/data-speech.service';
import { SpeechSettingsRevisionService } from './speech-settings-revision.service';

const CLOUD_CONSENT_OUTDATED_KEY = 'settings.speech.cloud-consent.outdated';
const CLOUD_HOST_CHANGED_KEY = 'settings.speech.cloud-host-changed';
const HOUSE_KEYS: readonly string[] = [AuthErrorKeys.NOT_FROM_HERE, AuthErrorKeys.HOUSE_UNREACHABLE, AuthErrorKeys.PROOF_NEEDED, AuthErrorKeys.OWN_PAGE];

@Injectable()
export class SpeechSettingsPageService {
  private readonly api = inject(DataSpeechService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly wait = inject(KC_WAIT);
  private readonly revision = inject(SpeechSettingsRevisionService);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly settingsResource = new LoadedResource<SpeechSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private readonly statusResource = new LoadedResource<SpeechStatus | null>((quiet) => this.api.status(quiet), null, this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;
  readonly status = this.statusResource.value;
  readonly statusLoading = this.statusResource.loading;
  readonly statusErrorKey = this.statusResource.errorKey;

  constructor() {
    toObservable(this.status)
      .pipe(
        switchMap((status) => (this.modelPending(status) ? this.wait(SPEECH_MODEL_POLL_MS).pipe(repeat()) : EMPTY)),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.statusResource.refresh());
  }

  load(): void {
    this.settingsResource.load();
    this.statusResource.load();
  }

  reload(): void {
    for (const resource of [this.settingsResource, this.statusResource]) {
      if (resource.loading()) resource.load();
      else resource.refresh();
    }
  }

  loadStatus(): void {
    this.statusResource.load();
  }

  save(request: UpdateSpeechSettingsRequest): Observable<WriteResult> {
    const write = this.api.updateSettings(request);
    if (request.recognitionHost === undefined) return this.written(write);
    return this.written(write, () => this.hostOutdated(CLOUD_HOST_CHANGED_KEY));
  }

  /** For a change that does not choose the engine: the save route wants one, so the one the server holds now is sent along. */
  withStoredEngine(request: UpdateSpeechSettingsRequest, send: (current: UpdateSpeechSettingsRequest) => Observable<WriteResult>): Observable<WriteResult> {
    return this.api.settings().pipe(
      switchMap(({ engine }) => send({ ...request, engine })),
      catchError((error: unknown) => of(this.failed(error))),
    );
  }

  /** The owner's yes to download exactly these models. */
  installModels(modelIds: readonly string[]): Observable<WriteResult> {
    return this.written(this.api.installModels(modelIds));
  }

  agree(question: SpeechCloudQuestion): Observable<WriteResult> {
    return this.written(this.api.agreeToCloud(question), () => this.hostOutdated(CLOUD_CONSENT_OUTDATED_KEY));
  }

  withdraw(question: SpeechCloudQuestion): Observable<WriteResult> {
    return this.written(this.api.withdrawCloud(question));
  }

  // The address moved since it was shown: show the present one with the text.
  private hostOutdated(key: string): string {
    this.load();
    return key;
  }

  /** @param conflict - Text for a 409 of this write; the save route names its own reason */
  private written(write: Observable<void>, conflict?: () => string): Observable<WriteResult> {
    return write.pipe(
      tap(() => {
        this.load();
        this.revision.changed();
      }),
      map((): WriteResult => ({ errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => of(this.failed(error, conflict))),
    );
  }

  private failed(error: unknown, conflict?: () => string): WriteResult {
    if (this.handledByApp(error)) return { errorKey: null, sessionEnded: false, handledByApp: true };
    const status = statusOf(error);
    if (conflict !== undefined && status === HttpStatus.CONFLICT) {
      return { errorKey: conflict(), sessionEnded: false };
    }
    const failure = authFailure(error);
    if (failure.freshSignInRequired || isRecoveryRestricted(error) || HOUSE_KEYS.includes(failure.errorKey)) return { errorKey: failure.errorKey, sessionEnded: false };
    return {
      errorKey: speechSaveErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
      sessionEnded: status === HttpStatus.UNAUTHORIZED,
    };
  }

  private modelPending(status: SpeechStatus | null): boolean {
    return (
      status?.chosenModel === SpeechModelInstallState.INSTALLING ||
      status?.chosenModel === SpeechModelInstallState.FAILED_WILL_RETRY ||
      status?.missingModels?.some((model) => model.state === SpeechMissingModelState.INSTALLING) === true
    );
  }
}
