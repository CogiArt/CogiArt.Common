// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stands in for the client shell on the sections page: the apps of a variant, no navigation at all, and one failed jump in the
 * variant with a silent app.
 */
import { Injectable, signal } from '@angular/core';
import { KcShellMessage, KcShellRole } from '@cogiart/common/core';
import { SectionsPageParams } from './sections-page-params.interface';

@Injectable()
export class DemoSectionsBridge {
  readonly listening = signal(false);
  readonly roles = signal<readonly KcShellRole[] | null>(null);
  private variant: SectionsPageParams['variant'] = 'plain';

  show(variant: SectionsPageParams['variant']): void {
    this.variant = variant;
    if (variant === 'plain') return;
    this.listening.set(true);
    this.roles.set([
      { role: 'listen', name: 'Alpha', state: variant === 'silent' ? 'silent' : 'answers', handover: true },
      { role: 'write', name: 'Beta', state: 'answers', handover: true },
      { role: 'conduct', name: 'Gamma', state: 'answers', handover: true },
    ]);
  }

  onMessage(listener: (message: KcShellMessage) => void): () => void {
    queueMicrotask(() => {
      if (this.variant === 'silent') listener({ type: 'open-result', role: 'conduct', status: 'failed', reason: 'not-front' });
    });
    return () => undefined;
  }

  start(): void {}

  hasHouse(): boolean {
    return false;
  }

  requestRoles(): void {}

  navigate(): void {}
}
