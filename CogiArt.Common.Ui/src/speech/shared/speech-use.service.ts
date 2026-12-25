// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whether the person works with speech in this session (the life of the app): used the microphone, switched spoken replies on
 * themselves, or had a voice that was ready. The voice of the app says that it cannot speak only then. A service of its own, so
 * that a test that replaces the voice of the app needs nothing more.
 * @param used - True from the first note on
 * @param note - The person works with speech
 */
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class SpeechUseService {
  private noted = false;

  get used(): boolean {
    return this.noted;
  }

  note(): void {
    this.noted = true;
  }
}
