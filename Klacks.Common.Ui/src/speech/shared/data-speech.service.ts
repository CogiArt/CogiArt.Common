// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the speech routes below the app's API base (KC_API_BASE), through the app's HttpClient: the settings (read and
 * save), the status of the recognition, and the transcription. transcribe sends the raw WAV bytes as the body (no multipart, no
 * JSON) with the media type audio/wav and the language as a query parameter; with correct it also asks for the AI correction (the
 * query parameter correct=true; the server decides whether it runs, falls back to the recognised text on its own and says in
 * correction how it went). It is sent once, with no retry, because a repeated request would send the audio again.
 * @param body - The new speech settings
 * @param wav - The recording as a mono 16-bit PCM WAV file
 * @param language - The language of the recording: de, en, fr or it
 * @param correct - True asks the server for the AI correction of the recognised text (the input bar); false never spends tokens (the microphone test)
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE, UiLanguage } from '../../core';
import { SPEECH_CORRECT_PARAMETER, SPEECH_LANGUAGE_PARAMETER, WAV_MEDIA_TYPE } from './speech.constants';
import { SpeechRoutes } from './speech-routes.constants';
import { SpeechSettings } from './speech-settings.interface';
import { SpeechStatus } from './speech-status.interface';
import { TranscriptionResult } from './transcription-result.interface';
import { UpdateSpeechSettingsRequest } from './update-speech-settings-request.interface';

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

  status(): Observable<SpeechStatus> {
    return this.http.get<SpeechStatus>(`${this.apiBase}${SpeechRoutes.STATUS}`);
  }

  transcribe(wav: Blob, language: UiLanguage, correct = false): Observable<TranscriptionResult> {
    return this.http.post<TranscriptionResult>(`${this.apiBase}${SpeechRoutes.TRANSCRIBE}`, wav, {
      headers: { [CONTENT_TYPE]: WAV_MEDIA_TYPE },
      params: correct ? { [SPEECH_LANGUAGE_PARAMETER]: language, [SPEECH_CORRECT_PARAMETER]: true } : { [SPEECH_LANGUAGE_PARAMETER]: language },
    });
  }
}
