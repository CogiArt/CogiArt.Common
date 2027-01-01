// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** What the app's microphone is doing, for the frame to show; the recording itself stays in the app. */
export interface KcFrameBarSpeech {
  readonly phase: 'idle' | 'starting' | 'recording' | 'sending';
  readonly level: number;
  readonly available: boolean;
  readonly localUnreachable: boolean;
  readonly consentNeeded: boolean;
  readonly choiceNeeded: boolean;
  readonly talkMode: boolean;
  readonly talkModeOffered: boolean;
  readonly listening: boolean;
  readonly uncorrected: boolean;
  readonly messageKey: string | null;
  readonly messageParams: Readonly<Record<string, unknown>>;
  readonly conversation?: boolean;
  readonly barUnseen?: boolean;
}
