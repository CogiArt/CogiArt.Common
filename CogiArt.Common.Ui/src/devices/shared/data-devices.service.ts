// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Devices area below the app's API base (KC_API_BASE), through the app's HttpClient: the settings, the list of
 * devices, a new pairing code (the answer holds the code once), the state of the code, cancelling it, renaming and revoking a device,
 * one page of the device audit (newest first). Every write is sent once, with no retry.
 * @param body - The label and the optional scope of the device to come
 * @param deviceId - The id of a device
 * @param label - The owner's new label, empty to clear it
 * @param page - The audit page, counted from 1
 * @param pageSize - The rows per audit page (the API caps it)
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { KC_API_BASE, kcBackgroundContext } from '../../core';
import { KC_OWN_PROOF_ACTIONS } from '../../auth/own-proof/kc-own-proof-actions.constants';
import { ownProofContext } from '../../auth/own-proof/kc-own-proof-context.helper';
import { CreatePairingCodeRequest } from './create-pairing-code-request.interface';
import { CreatedPairingCode } from './created-pairing-code.interface';
import { DeviceEvent } from './device-event.interface';
import { deviceRoute, DevicesRoutes } from './devices-routes.constants';
import { DevicesSettings } from './devices-settings.interface';
import { PairedDevice } from './paired-device.interface';
import { PairingCodeStatus } from './pairing-code-status.interface';

@Injectable({ providedIn: 'root' })
export class DataDevicesService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);

  settings(): Observable<DevicesSettings> {
    return this.http.get<DevicesSettings>(this.url(DevicesRoutes.SETTINGS));
  }

  devices(): Observable<readonly PairedDevice[]> {
    return this.http.get<readonly PairedDevice[]>(this.url(DevicesRoutes.DEVICES));
  }

  createCode(body: CreatePairingCodeRequest): Observable<CreatedPairingCode> {
    return this.http.post<CreatedPairingCode>(this.url(DevicesRoutes.PAIRING_CODE), body, { context: ownProofContext(KC_OWN_PROOF_ACTIONS.devicePair, body.label) });
  }

  codeStatus(): Observable<PairingCodeStatus> {
    return this.http.get<PairingCodeStatus>(this.url(DevicesRoutes.PAIRING_CODE), { context: kcBackgroundContext() });
  }

  cancelCode(): Observable<void> {
    return this.http.delete<void>(this.url(DevicesRoutes.PAIRING_CODE));
  }

  rename(deviceId: string, label: string): Observable<void> {
    return this.http.put<void>(this.url(deviceRoute(deviceId)), { label });
  }

  revoke(deviceId: string): Observable<void> {
    return this.http.delete<void>(this.url(deviceRoute(deviceId)));
  }

  events(page: number, pageSize: number): Observable<readonly DeviceEvent[]> {
    return this.http.get<readonly DeviceEvent[]>(this.url(DevicesRoutes.EVENTS), { params: { page, pageSize } });
  }

  private url(route: string): string {
    return `${this.apiBase}${route}`;
  }
}
