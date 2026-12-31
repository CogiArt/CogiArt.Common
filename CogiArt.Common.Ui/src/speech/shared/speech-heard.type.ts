// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How words that were given to the voice ended: played to their end (which says nothing about a muted device), stopped before that by
 * the person or the app, or unheard, because the audio stayed closed or a part of them brought no sound.
 */
export type SpeechHeard = 'played' | 'stopped' | 'unheard';
