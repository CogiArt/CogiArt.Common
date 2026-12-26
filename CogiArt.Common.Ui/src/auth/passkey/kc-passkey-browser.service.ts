// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The browser's passkey dialogs. A cancel or a refusal of the browser rejects. */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { assertionJson, attestationJson, creationOptions, requestOptions } from './kc-passkey-codec.helper';

@Injectable({ providedIn: 'root' })
export class KcPasskeyBrowser {
  private readonly view = inject(DOCUMENT).defaultView;

  get available(): boolean {
    return !!this.view?.navigator.credentials && 'PublicKeyCredential' in this.view;
  }

  async create(options: Record<string, unknown>): Promise<Record<string, unknown>> {
    return attestationJson(this.required(await this.view?.navigator.credentials.create({ publicKey: creationOptions(options) })));
  }

  async use(options: Record<string, unknown>): Promise<Record<string, unknown>> {
    return assertionJson(this.required(await this.view?.navigator.credentials.get({ publicKey: requestOptions(options) })));
  }

  private required(credential: Credential | null | undefined): PublicKeyCredential {
    if (!credential) throw new Error('no passkey');
    return credential as PublicKeyCredential;
  }
}
