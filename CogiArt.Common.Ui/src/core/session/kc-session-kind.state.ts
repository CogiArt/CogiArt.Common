// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The kind of the session, readable without an injector: the helpers that turn a failure into a text key are plain functions. Only
 * KcSessionRestrictionService writes it, and takes it back when it ends. It chooses texts and never what is allowed.
 * @param kind - What the session state said last
 */
import { signal } from '@angular/core';
import { KcSessionKindValue } from './kc-session-kind.constants';
import { KcSessionKind } from './kc-session-kind.type';

const current = signal<KcSessionKind>(KcSessionKindValue.OWN);

export const kcSessionKind = current.asReadonly();

export function setKcSessionKind(kind: KcSessionKind): void {
  current.set(kind);
}
