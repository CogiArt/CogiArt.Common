// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// The tables of the Auth area with the reference app's names, their check constraints and the locking statements: the owner row lock
/// (a new session and a password change run one after the other) and the brake lock (the mode conflicts with itself and with every row
/// change, so reservations and removals run one after the other). The kinds, outcomes and methods are open upwards (an app adds its own);
/// the device names are the library's closed lists.
/// </summary>
public static class AuthTables
{
    public const string OwnerAccount = "owner_account";
    public const string OwnerSession = "owner_session";
    public const string RecoveryCode = "owner_recovery_code";
    public const string Throttle = "auth_throttle";
    public const string SignInEvent = "sign_in_event";

    public const string OwnerSingleRowName = "ck_owner_account_single_row";
    public const string OwnerTotpName = "ck_owner_account_totp";
    public const string RecoveryCodeOwnerIndexName = "ix_owner_recovery_code_owner_id";
    public const string SessionTokenHashIndexName = "ix_owner_session_token_hash";
    public const string SessionOwnerIndexName = "ix_owner_session_owner_id";
    public const string SessionAuthMethodName = "ck_owner_session_auth_method";
    public const string SessionDevicePlatformName = "ck_owner_session_device_platform";
    public const string SessionDeviceBrowserName = "ck_owner_session_device_browser";
    public const string SessionExpiryName = "ck_owner_session_expiry";
    public const string SessionTokenHashName = "ck_owner_session_token_hash";
    public const string ThrottleCountsName = "ck_auth_throttle_counts";
    public const string EventOccurredIndexName = "ix_sign_in_event_occurred_utc";
    public const string EventKindName = "ck_sign_in_event_kind";
    public const string EventOutcomeName = "ck_sign_in_event_outcome";
    public const string EventMethodName = "ck_sign_in_event_method";
    public const string EventDevicePlatformName = "ck_sign_in_event_device_platform";
    public const string EventDeviceBrowserName = "ck_sign_in_event_device_browser";

    public const string OwnerTotp =
        "(protected_totp_secret IS NULL AND totp_enrolled_utc IS NULL AND totp_last_step IS NULL) "
        + "OR (protected_totp_secret IS NOT NULL AND totp_enrolled_utc IS NOT NULL)";

    public const string SessionAuthMethod = "auth_method >= 0";
    public const string SessionExpiry = "idle_expires_utc > created_utc AND absolute_expires_utc > created_utc";
    public const string ThrottleCounts = "failures >= 0 AND lock_level >= 0";
    public const string EventKind = "kind >= 0";
    public const string EventOutcome = "outcome >= 0";
    public const string EventMethod = "method IS NULL OR method >= 0";

    public const string OwnerRowLockSql = "SELECT password_hash AS \"Value\" FROM owner_account WHERE id = {0} FOR UPDATE";
    public const string OwnerCredentialVersionLockSql = "SELECT credential_version AS \"Value\" FROM owner_account WHERE id = {0} FOR UPDATE";

    /// <summary>
    /// How long a step inside a transaction waits for a lock before it gives up, for a step that must not hang on it. The steps that hold
    /// the owner row take milliseconds.
    /// </summary>
    public const string ShortLockWaitSql = "SET LOCAL lock_timeout = '3s'";

    /// <summary>
    /// Drawn per row, from 2 to 2^48 + 1: a number read from one owner row fits no other one, and there is room for every raise.
    /// </summary>
    public const string OwnerCredentialVersionDefault = "(floor(random() * 281474976710656))::bigint + 2";

    public const string ThrottleLockSql = "LOCK TABLE auth_throttle IN SHARE ROW EXCLUSIVE MODE";

    private const string DevicePlatformColumn = "device_platform";
    private const string DeviceBrowserColumn = "device_browser";

    public static string OwnerSingleRow { get; } = $"id = {SingleOwnerId.OwnerId}";

    public static string SessionTokenHash { get; } = "token_hash ~ '^[0-9a-f]{" + AuthFieldLimits.SessionTokenHashLength + "}$'";

    public static string DevicePlatform { get; } = InRange<DevicePlatform>(DevicePlatformColumn);

    public static string DeviceBrowser { get; } = InRange<DeviceBrowser>(DeviceBrowserColumn);

    private static string InRange<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetValues<TEnum>().Select(value => Convert.ToInt16(value, System.Globalization.CultureInfo.InvariantCulture)))})";
}