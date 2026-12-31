// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SignInLog;

/// <summary>
/// What a row of the sign-in log records, with the reference app's numbers. <c>SignInReset</c> is written by the owner reset, which lifts
/// every lock; <c>SecondFactorRefused</c> is a sign-in whose password was right and whose authenticator or recovery code was wrong (the
/// answer does not tell the two apart, the owner's log does). The library writes 0 to 19 and, the low numbers being used up, from
/// 10000 on; an app records its own kinds from <see cref="FirstAppKind"/> to 9999 (the database accepts any number from 0). Stored as a small integer: never renumber.
/// </summary>
public enum SignInEventKind : short
{
    SignIn = 0,
    Setup = 1,
    PasswordChange = 2,
    SignOut = 3,
    DeviceSignOut = 4,
    SignOutEverywhere = 5,
    AddressLocked = 6,
    PasswordPathLocked = 7,
    RecoveryPathLocked = 8,
    PasswordChangeLocked = 9,
    SignInReset = 10,
    TotpEnabled = 11,
    TotpDisabled = 12,
    RecoveryCodesRenewed = 13,
    StepUp = 14,
    StepUpLocked = 15,
    SecondFactorRefused = 16,
    PasskeyAdded = 17,
    PasskeyRemoved = 18,
    LocksLifted = 19,
    FirstAppKind = 20,

    /// <summary>A further app connected to this source (<c>SignInLogAppLinkEvents</c>).</summary>
    AppConnected = 10_000,

    /// <summary>A sensitive action was proven with its own proof; a refused proof is recorded under this kind too.</summary>
    ActionConfirmed = 10_001,

    /// <summary>With the own proof on: a provider was switched on, or the default or a task model was chosen (none needs a proof).</summary>
    AiSettingChanged = 10_002,

    /// <summary>The owner agreed that recordings or texts go to a named cloud service.</summary>
    CloudConsentGiven = 10_003,

    /// <summary>A linked app took over a new address of an AI service from its source.</summary>
    AiAddressChanged = 10_004,

    /// <summary>Root created a link that opens this app once while the house cannot sign the owner in.</summary>
    EmergencyLinkCreated = 10_005,

    /// <summary>This app was opened with such a link.</summary>
    EmergencyLinkUsed = 10_006,

    /// <summary>The owner's sign-in was taken over from another app of this installation.</summary>
    SignInTakenOver = 10_007,

    /// <summary>
    /// A notice whose event has no row of its own was closed (marked as seen, or replaced by a newer one): this number plus the one of the
    /// <see cref="Core.Notices.OwnerSecurityNoticeKind"/>. The row is dated when the event happened.
    /// </summary>
    NoticeRead = 10_100,

    /// <summary>A shorter time for keeping conversations: this number plus the chosen days.</summary>
    ShorterRetentionRead = 11_000,
}