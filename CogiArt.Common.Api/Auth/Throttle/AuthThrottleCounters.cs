// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace CogiArt.Common.Api.Auth.Throttle;

/// <summary>
/// Which brake counters an attempt counts on, with the reference app's keys, always the whole-way counter first: the password way
/// (password alone or with an authenticator code) on <c>pw:global</c> and <c>pw:ip:&lt;prefix&gt;</c>; the recovery-code way on its own
/// address counter <c>rc:ip:&lt;prefix&gt;</c> and, behind a right password, on <c>rc:global</c> (a wrong password counts on
/// <c>rc:shadow</c>, which never locks, so both do the same work); every attempt on the recovery-code way also counts like the password way
/// (<c>pw:global</c> and <c>pw:ip</c>, strike rule included), so that way opens no second door for guessing passwords; the password change of a
/// session on <c>pwchange:session:&lt;id&gt;</c>; the step-up of a session on <c>stepup:session:&lt;id&gt;</c>,
/// that of a session of the shared sign-in also on <c>stepup:linked</c>; a passkey as own proof on <c>passkey:session:&lt;id&gt;</c>. The whole password way
/// escalates only in the server mode. The address is the one the server knows (after the trusted proxy): IPv4 as it is, IPv6 cut to its
/// /64 network (also for the strike markers and the remembered addresses); an unknown or unreadable address counts in one shared bucket,
/// never in none.
/// </summary>
public static class AuthThrottleCounters
{
    public const string PasswordPathKey = "pw:global";
    public const string AddressKeyPrefix = "pw:ip:";
    public const string UnknownAddress = "unknown";
    public const string PasswordChangeKeyPrefix = "pwchange:session:";
    public const string RecoveryPathKey = "rc:global";
    public const string RecoveryPathShadowKey = "rc:shadow";
    public const string RecoveryAddressKeyPrefix = "rc:ip:";
    public const string StepUpKeyPrefix = "stepup:session:";
    public const string PasskeyKeyPrefix = "passkey:session:";
    public const string DerivedStepUpKey = "stepup:linked";
    public const string StrikeMarkerKeyPrefix = "pw:strike:";
    public const string StrikeBudgetKey = "pw:strikes";
    public const string GoodAddressKeyPrefix = "pw:good:";
    public const string PairingAddressKeyPrefix = "pair:ip:";

    /// <summary>The key prefixes of the address counters; the sweep removes their rows after the address window.</summary>
    public static IReadOnlyList<string> AddressKeyPrefixes { get; } = [AddressKeyPrefix, RecoveryAddressKeyPrefix, PairingAddressKeyPrefix];

    private const int BitsPerByte = 8;
    private const string PrefixLengthSeparator = "/";
    private const string SessionKeyFormat = "N";

    public static AuthThrottlePolicy AddressPolicy { get; } = Plain(
        AuthThrottleDefaults.AddressMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.AddressWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.AddressLockMinutes));

    /// <summary>The rule of an address while the whole password way is locked: its first failure locks it.</summary>
    public static AuthThrottlePolicy StrikePolicy { get; } = Plain(
        1,
        TimeSpan.FromMinutes(AuthThrottleDefaults.AddressWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.StrikeLockMinutes));

    public static AuthThrottlePolicy PasswordPathPolicy { get; } = new(
        AuthThrottleDefaults.PasswordPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathWindowHours),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes),
        TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathMaxLockHours),
        true);

    public static AuthThrottlePolicy LocalPasswordPathPolicy { get; } = Plain(
        AuthThrottleDefaults.PasswordPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.PasswordPathWindowHours),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordPathFirstLockMinutes));

    public static AuthThrottlePolicy PasswordChangePolicy { get; } = Plain(
        AuthThrottleDefaults.PasswordChangeMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.PasswordChangeLockMinutes));

    public static AuthThrottlePolicy RecoveryPathPolicy { get; } = Plain(
        AuthThrottleDefaults.RecoveryPathMaxFailures,
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathWindowHours),
        TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathLockHours));

    public static AuthThrottlePolicy RecoveryPathShadowPolicy { get; } = Plain(
        int.MaxValue, TimeSpan.FromHours(AuthThrottleDefaults.RecoveryPathWindowHours), TimeSpan.Zero);

    public static AuthThrottlePolicy StepUpPolicy { get; } = Plain(
        AuthThrottleDefaults.StepUpMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes));

    public static AuthThrottlePolicy EscalatingStepUpPolicy { get; } = new(
        AuthThrottleDefaults.StepUpMaxFailures,
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpWindowMinutes),
        TimeSpan.FromMinutes(AuthThrottleDefaults.StepUpLockMinutes),
        TimeSpan.FromHours(AuthThrottleDefaults.StepUpMaxLockHours),
        true,
        TimeSpan.FromDays(AuthThrottleDefaults.StepUpLevelDays));

    /// <summary>The key of the step-up brake of one session.</summary>
    public static string SessionStepUpKey(Guid sessionId) =>
        StepUpKeyPrefix + sessionId.ToString(SessionKeyFormat, CultureInfo.InvariantCulture);

    /// <summary>The key of the passkey brake of one session.</summary>
    public static string SessionPasskeyKey(Guid sessionId) =>
        PasskeyKeyPrefix + sessionId.ToString(SessionKeyFormat, CultureInfo.InvariantCulture);

    /// <summary>The key of the password-change brake of one session.</summary>
    public static string SessionPasswordChangeKey(Guid sessionId) =>
        PasswordChangeKeyPrefix + sessionId.ToString(SessionKeyFormat, CultureInfo.InvariantCulture);

    /// <summary>The whole recovery-code way, counted only behind a right password.</summary>
    public static AuthThrottleCounter RecoveryPath { get; } = new(RecoveryPathKey, RecoveryPathPolicy, AuthThrottleScope.RecoveryPath);

    /// <summary>The shadow of <see cref="RecoveryPath"/> a wrong password counts on; it never locks.</summary>
    public static AuthThrottleCounter RecoveryPathShadow { get; } =
        new(RecoveryPathShadowKey, RecoveryPathShadowPolicy, AuthThrottleScope.RecoveryPath);

    /// <summary>The longest window of any counter: a row whose window began earlier and that holds no lock is stale.</summary>
    public static TimeSpan LongestWindow { get; } = new[]
    {
        AddressPolicy.Window, PasswordPathPolicy.Window, PasswordChangePolicy.Window, RecoveryPathPolicy.Window, StepUpPolicy.Window,
    }.Max();

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    /// <param name="serverMode">True in the server mode: the whole password way escalates only there</param>
    public static IReadOnlyList<AuthThrottleCounter> ForPassword(string? ip, bool serverMode) =>
        [PasswordPath(serverMode), new(AddressKey(ip), AddressPolicy, AuthThrottleScope.Address)];

    /// <param name="serverMode">True in the server mode</param>
    /// <returns>The whole password way alone</returns>
    public static IReadOnlyList<AuthThrottleCounter> ForPasswordPath(bool serverMode) => [PasswordPath(serverMode)];

    /// <param name="ip">The client address of the attempt, or null when the server does not know it</param>
    public static AuthThrottleCounter ForRecoveryAddress(string? ip) =>
        new(AddressKey(ip, RecoveryAddressKeyPrefix), AddressPolicy, AuthThrottleScope.RecoveryAddress);

    /// <summary>The address counter of the device pairing route (the address rule of the password way, its own key).</summary>
    /// <param name="ip">The client address of the try, or null when the server does not know it</param>
    public static AuthThrottleCounter ForPairingAddress(string? ip) => new(AddressKey(ip, PairingAddressKeyPrefix), AddressPolicy, AuthThrottleScope.PairingAddress);

    /// <param name="sessionId">The session that asks for the change</param>
    public static IReadOnlyList<AuthThrottleCounter> ForPasswordChange(Guid sessionId) =>
        [new(SessionPasswordChangeKey(sessionId), PasswordChangePolicy, AuthThrottleScope.PasswordChange)];

    /// <param name="sessionId">The session that asks for the step-up (or another check of its second factor)</param>
    /// <param name="escalates">True when every lock after the first is twice as long</param>
    public static IReadOnlyList<AuthThrottleCounter> ForStepUp(Guid sessionId, bool escalates = false) =>
        [new(SessionStepUpKey(sessionId), escalates ? EscalatingStepUpPolicy : StepUpPolicy, AuthThrottleScope.StepUp)];

    /// <param name="sessionId">The session that answers with a passkey</param>
    /// <returns>A brake of its own: it never closes the way with password and code</returns>
    public static IReadOnlyList<AuthThrottleCounter> ForPasskey(Guid sessionId) =>
        [new(SessionPasskeyKey(sessionId), StepUpPolicy, AuthThrottleScope.StepUp)];

    /// <summary>The brake all sessions of the shared sign-in share for their step-ups; only they can count on it.</summary>
    /// <param name="serverMode">True in the server mode: the lock escalates there</param>
    public static AuthThrottleCounter ForDerivedStepUp(bool serverMode) =>
        new(DerivedStepUpKey, serverMode ? EscalatingStepUpPolicy : StepUpPolicy, AuthThrottleScope.StepUp);

    /// <param name="ip">The client address, or null when the server does not know it</param>
    /// <param name="prefix">The key prefix of the way</param>
    public static string AddressKey(string? ip, string prefix = AddressKeyPrefix)
    {
        if (ip is null || !IPAddress.TryParse(ip, out var address))
        {
            return prefix + UnknownAddress;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return prefix + address;
        }

        var bytes = address.GetAddressBytes();
        var kept = AuthThrottleDefaults.Ipv6PrefixBits / BitsPerByte;
        Array.Clear(bytes, kept, bytes.Length - kept);
        return prefix + new IPAddress(bytes) + PrefixLengthSeparator + AuthThrottleDefaults.Ipv6PrefixBits.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The marker that an address has used its strike in the running lock of the whole password way.</summary>
    /// <param name="addressKey">The address counter key (<c>pw:ip:&lt;prefix&gt;</c>)</param>
    public static string StrikeMarkerKey(string addressKey) => StrikeMarkerKeyPrefix + addressKey[AddressKeyPrefix.Length..];

    private static AuthThrottleCounter PasswordPath(bool serverMode) =>
        new(PasswordPathKey, serverMode ? PasswordPathPolicy : LocalPasswordPathPolicy, AuthThrottleScope.PasswordPath);

    private static AuthThrottlePolicy Plain(int maxFailures, TimeSpan window, TimeSpan lockTime) => new(maxFailures, window, lockTime, lockTime, false);
}