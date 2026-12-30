// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the speech routes below the app's API base (KC_API_BASE), through the app's HttpClient: the settings (read and
 * save), the status of the recognition, the transcription, the voice and its status, the request to install missing models and the switch for spoken
 * replies of this app. transcribe sends the raw WAV bytes as the body (no multipart, no
 * JSON) with the media type audio/wav and the language as a query parameter; with correct it also asks for the AI correction (the
 * query parameter correct=true; the server decides whether it runs, falls back to the recognised text on its own and says in
 * correction how it went), and with localOnly the server refuses the recording (409, kind LocalOnly) instead of sending it to a cloud
 * model. It is sent once, with no retry, because a repeated request would send the audio again. synthesize sends
 * one piece of text as JSON and gets the audio as bytes (null for the answer 204, "nothing to speak"); it is sent once too, and a
 * failure carries its error body as bytes. voiceStatus asks whether the voice can be used and what was chosen for it.
 * @param body - The new speech settings
 * @param wav - The recording as a mono 16-bit PCM WAV file
 * @param text - The piece of text to speak
 * @param language - The language of the recording or of the voice: de, en, fr or it
 * @param correct - True asks the server for the AI correction of the recognised text (the input bar); false never spends tokens (the microphone test)
 * @param localOnly - True forbids a cloud model for this recording (the conversation mode)
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { HttpStatus, KC_API_BASE, UiLanguage, kcBackgroundContext } from '../../core';
import { SPEECH_CORRECT_PARAMETER, SPEECH_LANGUAGE_PARAMETER, SPEECH_LOCAL_ONLY_PARAMETER, WAV_MEDIA_TYPE } from './speech.constants';
import { SpeechCloudQuestion } from './speech-cloud-question.interface';
import { SpeechRoutes } from './speech-routes.constants';
import { SpeechSettings } from './speech-settings.interface';
import { SpeechStatus } from './speech-status.interface';
import { TranscriptionResult } from './transcription-result.interface';
import { UpdateSpeechSettingsRequest } from './update-speech-settings-request.interface';
import { VoiceStatus } from './voice-status.interface';

const CONTENT_TYPE = 'Content-Type';

@Injectable({ providedIn: 'root' })
export class DataSpeechService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  settings(): Observable<SpeechSettings> {
    return this.http.get<SpeechSettings>(`${this.apiBase}${SpeechRoutes.SETTINGS}`);
  }

  updateSettings(body: UpdateSpeechSettingsRequest): Observable<void> {
    return this.http.put<void>(`${this.apiBase}${SpeechRoutes.SETTINGS}`, body);
  }

  agreeToCloud(question: SpeechCloudQuestion): Observable<void> {
    return this.http.post<void>(`${this.apiBase}${SpeechRoutes.CLOUD_CONSENT}`, question);
  }

  withdrawCloud(question: SpeechCloudQuestion): Observable<void> {
    return this.http.delete<void>(`${this.apiBase}${SpeechRoutes.CLOUD_CONSENT}`, { body: question });
  }

  installModels(modelIds: readonly string[]): Observable<void> {
    return this.http.post<void>(`${this.apiBase}${SpeechRoutes.MODELS_INSTALL}`, { modelIds });
  }

  setSpokenReplies(spokenReplies: boolean): Observable<void> {
    return this.http.put<void>(`${this.apiBase}${SpeechRoutes.SPOKEN_REPLIES}`, { spokenReplies });
  }

  status(background = false): Observable<SpeechStatus> {
    return this.http.get<SpeechStatus>(`${this.apiBase}${SpeechRoutes.STATUS}`, { context: kcBackgroundContext(background) });
  }

  transcribe(wav: Blob, language: UiLanguage, correct = false, localOnly = false): Observable<TranscriptionResult> {
    return this.http.post<TranscriptionResult>(`${this.apiBase}${SpeechRoutes.TRANSCRIBE}`, wav, {
      headers: { [CONTENT_TYPE]: WAV_MEDIA_TYPE },
      params: {
        [SPEECH_LANGUAGE_PARAMETER]: language,
        ...(correct ? { [SPEECH_CORRECT_PARAMETER]: true } : {}),
        ...(localOnly ? { [SPEECH_LOCAL_ONLY_PARAMETER]: true } : {}),
      },
    });
  }

  synthesize(text: string, language: UiLanguage): Observable<ArrayBuffer | null> {
    return this.http
      .post(`${this.apiBase}${SpeechRoutes.SYNTHESIZE}`, { text, language }, { responseType: 'arraybuffer', observe: 'response' })
      .pipe(
        map((response) =>
          response.status === HttpStatus.NO_CONTENT || response.body === null || response.body.byteLength === 0 ? null : response.body,
        ),
      );
  }

  voiceStatus(background = false): Observable<VoiceStatus> {
    return this.http.get<VoiceStatus>(`${this.apiBase}${SpeechRoutes.VOICE}`, { context: kcBackgroundContext(background) });
  }
}
