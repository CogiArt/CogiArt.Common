// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A bar that a frame draws for an app, as plain data both ways. The app stays the owner of its text, its recording and every call
 * to its server; the frame is only the field and the buttons at a distance and never writes anything in the app's name. The
 * frame contract carries both as opaque objects, so the core entry reaches nothing of the bar.
 */
import type { KcBarCommand, KcBarContent } from '../content/kc-bar-content.interface';
import type { KcBarForeignInsertion } from '../field/kc-bar-foreign-insertion.interface';
import type { KcBarRoleName } from '../kc-bar-role.type';
import type { KcBarRun } from '../provenance/kc-bar-run.interface';
import type { KcFrameBarSpeech } from './kc-frame-bar-speech.interface';

export type { KcFrameBarSpeech } from './kc-frame-bar-speech.interface';

export interface KcFrameBarState {
  /** Which building of the app’s bar this is; a new one has taken up nothing, so it gets a field of its own. */
  readonly build: number;
  /** The number of the last change from the frame the app has taken up; a frame keeps its field while this is behind. */
  readonly seen: number;
  readonly role: KcBarRoleName;
  readonly roleName: string;
  readonly roleSwitchable: boolean;
  readonly awaitingAnswer: boolean;
  readonly canSend: boolean;
  readonly busy: boolean;
  readonly multiline: boolean;
  readonly microphoneLocked: boolean;
  /** The app's field: its own words with their origins, and how it is labelled. */
  readonly runs: readonly KcBarRun[];
  readonly label: string;
  readonly placeholder: string;
  readonly maxLength: number | null;
  readonly disabled: boolean;
  /** True: pasted and dropped text does not enter the field, the app takes it apart. */
  readonly divert: boolean;
  readonly content: KcBarContent;
  readonly speech: KcFrameBarSpeech | null;
}

export type KcFrameBarCommand =
  | { readonly type: 'draft'; readonly seq: number; readonly runs: readonly KcBarRun[]; readonly start: number; readonly end: number }
  | { readonly type: 'foreign'; readonly seq: number; readonly insertion: KcBarForeignInsertion }
  | { readonly type: 'files'; readonly files: readonly File[] }
  | { readonly type: 'submit'; readonly seq: number; readonly runs: readonly KcBarRun[] }
  | { readonly type: 'stop' | 'roleIcon' | 'escape' }
  | { readonly type: 'content'; readonly command: KcBarCommand }
  | { readonly type: 'microphone' | 'talk' | 'endTalk' | 'cancelTalk' | 'barHidden' | 'barShown' };
