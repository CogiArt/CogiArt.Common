// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the device card: the settings of the Devices area and the list of devices, each loaded on its own so one failing read
 * does not hide the other; the pairing code of the pairing panel (create, state, cancel); rename and revoke. A write that worked
 * reloads the list, and so does a 404, so a stale device disappears. An error the app handles itself (KC_ERROR_HANDLED_BY_APP, e.g. the
 * fresh sign-in) gives no text. Provided by the card, so the data ends with it; the code itself is never kept here.
 * @param label - The owner's name for the device to come, or its new name
 * @param scope - The scope of the device to come, null for the default
 * @param deviceId - The id of a device
 */
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { authFailure } from '../../auth/shared/auth-failure.helper';
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus, injectErrorHandledByApp, LoadedResource, statusOf } from '../../core';
import { CreatedPairingCode } from '../shared/created-pairing-code.interface';
import { DataDevicesService } from '../shared/data-devices.service';
import { DevicesSettings } from '../shared/devices-settings.interface';
import { DEVICES_WRITE_OK, devicesWriteFailure } from '../shared/devices-write-failure.helper';
import { DevicesWriteResult } from '../shared/devices-write-result.interface';
import { PairedDevice } from '../shared/paired-device.interface';
import { PairingCodeStatus } from '../shared/pairing-code-status.interface';

@Injectable()
export class DevicePageService {
  private readonly api = inject(DataDevicesService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly handledByApp = injectErrorHandledByApp();

  private readonly settingsResource = new LoadedResource<DevicesSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private readonly deviceResource = new LoadedResource<readonly PairedDevice[]>(() => this.api.devices(), [], this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly devices = this.deviceResource.value;
  readonly devicesAnswered = this.deviceResource.answered;
  readonly loading = computed(() => this.settingsResource.loading() || this.deviceResource.loading());
  readonly errorKey = computed(() => this.settingsResource.errorKey() ?? this.deviceResource.errorKey());

  load(): void {
    this.settingsResource.load();
    this.deviceResource.load();
  }

  reloadDevices(): void {
    this.deviceResource.load();
  }

  createCode(label: string, scope: string | null): Observable<{ readonly created: CreatedPairingCode | null; readonly result: DevicesWriteResult }> {
    const trimmed = label.trim();
    const body = { ...(trimmed === '' ? {} : { label: trimmed }), ...(scope === null ? {} : { scope }) };
    return this.api.createCode(body).pipe(
      map((created) => ({ created, result: DEVICES_WRITE_OK })),
      catchError((error: unknown) => of({ created: null, result: this.failure(error) })),
    );
  }

  codeStatus(): Observable<PairingCodeStatus | null> {
    return this.api.codeStatus().pipe(catchError(() => of(null)));
  }

  cancelCode(): Observable<void> {
    return this.api.cancelCode().pipe(catchError(() => of(undefined)));
  }

  rename(deviceId: string, label: string): Observable<DevicesWriteResult> {
    return this.write(this.api.rename(deviceId, label.trim()));
  }

  revoke(deviceId: string): Observable<DevicesWriteResult> {
    return this.write(this.api.revoke(deviceId));
  }

  private write(call: Observable<void>): Observable<DevicesWriteResult> {
    return call.pipe(
      map(() => DEVICES_WRITE_OK),
      tap(() => this.deviceResource.load()),
      catchError((error: unknown) => {
        if (statusOf(error) === HttpStatus.NOT_FOUND) this.deviceResource.load();
        return of(this.failure(error));
      }),
    );
  }

  private failure(error: unknown): DevicesWriteResult {
    if (this.handledByApp(error)) return { ...DEVICES_WRITE_OK, handledByApp: true };
    const refusedKey = authFailure(error).errorKey;
    if (refusedKey === AuthErrorKeys.FRESH_SIGN_IN || refusedKey === AuthErrorKeys.PROOF_NEEDED || refusedKey === AuthErrorKeys.NOT_FROM_HERE || refusedKey === AuthErrorKeys.HOUSE_UNREACHABLE) return { ...DEVICES_WRITE_OK, errorKey: refusedKey };
    return devicesWriteFailure(statusOf(error), error instanceof HttpErrorResponse ? error.error : null);
  }
}
