// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Throttle;

/// <summary>
/// What one counter of the persistent brake protects: one client address on the password way, the password way as a whole, the password
/// change of one session, one client address on the recovery-code way, the recovery-code way as a whole, the step-up of one session, one client address on the device pairing route. A
/// lock of one scope never closes a way that does not count on it.
/// </summary>
public enum AuthThrottleScope
{
    Address,
    PasswordPath,
    PasswordChange,
    RecoveryAddress,
    RecoveryPath,
    StepUp,
    PairingAddress,
}