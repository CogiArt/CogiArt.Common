// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus, RECOVERY_RESTRICTED_ERROR_KEY } from '../../core';
import { DevicesErrorKeys } from './devices-error-keys.constants';
import { DEVICES_WRITE_OK, devicesWriteFailure } from './devices-write-failure.helper';

describe('devicesWriteFailure', () => {
  it('names the refused field of a 400', () => {
    expect(devicesWriteFailure(HttpStatus.BAD_REQUEST, { errors: { Label: ['x'] } }).labelErrorKey).toBe(DevicesErrorKeys.LABEL);
    expect(devicesWriteFailure(HttpStatus.BAD_REQUEST, { errors: { Scope: ['x'] } }).scopeErrorKey).toBe(DevicesErrorKeys.SCOPE);
  });

  it('gives the card texts for 409, 404 and the recovery restriction', () => {
    expect(devicesWriteFailure(HttpStatus.CONFLICT, null).errorKey).toBe(DevicesErrorKeys.TOO_MANY);
    expect(devicesWriteFailure(HttpStatus.NOT_FOUND, null).errorKey).toBe(DevicesErrorKeys.GONE);
    expect(devicesWriteFailure(HttpStatus.RECOVERY_RESTRICTED, null).errorKey).toBe(RECOVERY_RESTRICTED_ERROR_KEY);
  });

  it('marks a 401 as an ended session without a text', () => {
    expect(devicesWriteFailure(HttpStatus.UNAUTHORIZED, null)).toEqual({ ...DEVICES_WRITE_OK, sessionEnded: true });
  });
});
