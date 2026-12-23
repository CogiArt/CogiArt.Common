// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Throttle;

/// <summary>
/// The numbers of the persistent sign-in brake, the reference app's values. Per client address on the password way:
/// <see cref="AddressMaxFailures"/> failures within <see cref="AddressWindowMinutes"/> minutes lock that address for
/// <see cref="AddressLockMinutes"/> minutes. The password way as a whole: <see cref="PasswordPathMaxFailures"/> failures within
/// <see cref="PasswordPathWindowHours"/> hours lock it for <see cref="PasswordPathFirstLockMinutes"/> minutes; in the server mode every
/// further failure then locks it again at once for twice as long, at most <see cref="PasswordPathMaxLockHours"/> hours, until a success
/// or a reset (the local mode keeps the fixed lock). While the whole way is locked, an address without a running failure gets one strike:
/// its failure locks it for <see cref="StrikeLockMinutes"/> minutes (the library's rule, so the owner is never shut out). The password
/// change and the step-up of one session: 5 failures within 15 minutes lock them for 15 minutes. The recovery-code way counts per address
/// like the password way and as a whole: <see cref="RecoveryPathMaxFailures"/> wrong codes behind a right password within
/// <see cref="RecoveryPathWindowHours"/> hours lock it for <see cref="RecoveryPathLockHours"/> hour. IPv6 counts by its first
/// <see cref="Ipv6PrefixBits"/> bits. A key is at most <see cref="AuthFieldLimits.ThrottleKeyLength"/> characters.
/// </summary>
public static class AuthThrottleDefaults
{
    public const int AddressMaxFailures = 5;
    public const int AddressWindowMinutes = 15;
    public const int AddressLockMinutes = 15;
    public const int PasswordPathMaxFailures = 10;
    public const int PasswordPathWindowHours = 24;
    public const int PasswordPathFirstLockMinutes = 15;
    public const int PasswordPathMaxLockHours = 24;
    public const int StrikeLockMinutes = 60;
    public const int PasswordChangeMaxFailures = 5;
    public const int PasswordChangeWindowMinutes = 15;
    public const int PasswordChangeLockMinutes = 15;
    public const int RecoveryPathMaxFailures = 10;
    public const int RecoveryPathWindowHours = 24;
    public const int RecoveryPathLockHours = 1;
    public const int StepUpMaxFailures = 5;
    public const int StepUpWindowMinutes = 15;
    public const int StepUpLockMinutes = 15;
    public const int StepUpMaxLockHours = 24;
    public const int StepUpLevelDays = 7;
    public const int Ipv6PrefixBits = 64;
}