// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One event of an answer that streams in: it begins, brings a piece of text, ends, or is cancelled. The app forwards the events
 * of its own answers to SpeechOutputController.answer.
 */
export type SpeechAnswerEvent = { readonly kind: 'begin' } | { readonly kind: 'text'; readonly text: string } | { readonly kind: 'end' } | { readonly kind: 'cancel' };
