// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The shared sign-in of an app that signs its owner in with the library's Auth area: everything of the owner follows the source.
/// </summary>
/// <param name="owners">The owner account</param>
/// <param name="sessions">The owner sessions</param>
/// <param name="rows">What the shared sign-in keeps</param>
/// <param name="recorder">The sign-in log</param>
/// <param name="time">The clock</param>
public sealed class LibrarySignInSessions(
    IOwnerAccountRepository owners,
    IOwnerSessionRepository sessions,
    ISignInLinkedRepository rows,
    SignInEventRecorder recorder,
    TimeProvider time) : ISignInLinkedSessions
{
    // In the owner's stamp: there was a password in this app when it was read.
    private const string OwnSignInSuffix = "+own";

    public Task<bool> IsActiveAsync(Guid sessionId) => sessions.IsActiveAsync(sessionId, Now(), CancellationToken.None);

    public Task RevokeAsync(Guid sessionId) => sessions.RevokeAsync(sessionId, Now());

    // The Auth area itself ends such a session at its time; the source is asked about it like about any other.
    public Task<bool?> EmergencyHoldsAsync(Guid sessionId, CancellationToken cancellationToken) => Task.FromResult<bool?>(null);

    public Task RevokeForLinkAsync() => sessions.RevokeOthersAsync(null, Now());

    public Task RevokeDerivedAsync() => rows.EndDerivedAsync(Now());

    // The rows go with the sessions they belong to.
    public Task TidyAsync() => Task.CompletedTask;

    public Task SignedOutEverywhereAsync(Guid linkId, DateTime? signalUtc) =>
        signalUtc is { } until ? rows.EndOpenedUntilAsync(until, Now()) : Task.CompletedTask;

    public async Task<string?> OwnerStampAsync(CancellationToken cancellationToken) =>
        await owners.FindAsync(cancellationToken) is { } owner
            ? owner.CredentialVersion.ToString(CultureInfo.InvariantCulture) + (owner.PasswordHash.Length > 0 ? OwnSignInSuffix : string.Empty)
            : null;

    // Here "signed out everywhere" and the end of the source's session do it all.
    public bool FollowsCredentials => false;

    public Task<long?> CredentialVersionAsync(Guid linkId) => Task.FromResult<long?>(null);

    public Task<bool> FollowCredentialsAsync(SignInActiveLink link, long? known, long version) => Task.FromResult(false);

    public bool ReportsLinkEnd => false;

    public bool AcceptsRestricted => true;

    // The session of an emergency link does not count: the sign-in at the house takes its place.
    public async Task<bool> HasSessionAsync(HttpContext http) =>
        await OwnerCookieSession.ReadAsync(http) is { AuthMethod: not OwnerAuthMethod.EmergencyLink };

    // Only while the owner signs in at the house: otherwise the app has its own step-up.
    public async Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken) =>
        await OwnerCookieSession.ReadAsync(http) is { } session && http.Features.Get<OwnerSessionFeature>() is { AtHouse: true }
            ? new SignInAppSession(session.Id, session.RecoveryRestricted || session.AuthMethod == OwnerAuthMethod.EmergencyLink)
            : null;

    public Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc) => rows.ConfirmAtSourceAsync(sessionId, confirmedUtc);

    public async Task<string?> AddAsync(HttpContext http, Guid sessionId, DateTime sourceEndsUtc, string ownerStamp, bool restricted)
    {
        var ownSignInSeen = ownerStamp.EndsWith(OwnSignInSuffix, StringComparison.Ordinal);
        var number = ownSignInSeen ? ownerStamp[..^OwnSignInSuffix.Length] : ownerStamp;
        if (!long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var credentialVersion))
        {
            return null;
        }

        var now = Now();
        var absolute = now.AddDays(OwnerSessionDefaults.AbsoluteDays);
        absolute = sourceEndsUtc < absolute ? sourceEndsUtc : absolute;
        var idle = now.AddHours(OwnerSessionDefaults.IdleHours);
        var token = OwnerSessionTokens.New();
        var device = SignInDeviceReader.Read(http);
        var session = new OwnerSession
        {
            Id = sessionId,
            OwnerId = SingleOwnerId.OwnerId,
            TokenHash = token.Hash,
            AuthMethod = OwnerAuthMethod.Linked,
            RecoveryRestricted = restricted,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = DateTime.UnixEpoch,
            IdleExpiresUtc = idle < absolute ? idle : absolute,
            AbsoluteExpiresUtc = absolute,
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };
        var replaced = await OwnerCookieSession.ReadAsync(http) is { AuthMethod: OwnerAuthMethod.EmergencyLink } emergency ? emergency.Id : (Guid?)null;
        return await sessions.AddAsync(session, credentialVersion, OwnerSessionDefaults.MaxActive, replaced, ownSignInSeen) ? token.PlainToken : null;
    }

    public async Task SignInAsync(HttpContext http, Guid sessionId, string secret)
    {
        await http.SignInOwnerAsync(secret);
        await recorder.RecordAsync(
            SignInEventKind.SignIn, SignInEventOutcome.Succeeded, OwnerAuthMethod.Linked, SignInDeviceReader.Read(http), sessionId);
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;
}
