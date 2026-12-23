// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of the profile picture copied from the linked app, for the profilePicture input of the app frame; empty while there is
 * none. An app calls load() once it is signed in; the source card keeps it current afterwards.
 * @param status - The link status the address is read from
 */
import { inject, Injectable, signal } from '@angular/core';
import { KC_API_BASE } from '../../core';
import { AppLinkRoutes } from './app-link-routes.constants';
import { AppLinkStatus } from './app-link-status.interface';
import { DataAppLinkService } from './data-app-link.service';

@Injectable({ providedIn: 'root' })
export class KcLinkedPictureService {
  private readonly api = inject(DataAppLinkService);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly address = signal('');
  readonly url = this.address.asReadonly();

  load(): void {
    this.api.status().subscribe({ next: (status) => this.accept(status), error: () => undefined });
  }

  accept(status: AppLinkStatus): void {
    const version = status.picture === 'Present' ? status.pictureVersion : null;
    this.address.set(version === null ? '' : `${this.apiBase}${AppLinkRoutes.PICTURE}?v=${encodeURIComponent(version)}`);
  }
}
