// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>An app with sessions of its own, in memory; the switches break one rule of the contract each.</summary>
internal sealed class FakeAppSessions : ISignInAppSessions, ISignInAppSessionsHarness, IAppSessionRestriction
{
    private static readonly TimeSpan FreshTime = TimeSpan.FromMinutes(15);

    private const string Stamp = "stamp-1";
    private const string Secret = "secret";
    private const int ProofTries = 5;

    private int _derivedFailures;
    private readonly Dictionary<Guid, int> _failuresBySession = [];

    internal List<FakeAppSession> Rows { get; } = [];

    internal List<DateTime> Kept { get; } = [];

    internal List<DateTime> OwnEnds { get; } = [];

    internal DateTime Now { get; set; } = DateTime.UtcNow;

    internal bool DerivedAreFresh { get; set; }

    internal bool DisplacesOwn { get; set; }

    internal bool BrakesPerSession { get; set; }

    internal bool DerivedEndingEndsOwn { get; set; }

    internal bool RevokesOwnById { get; set; }

    internal bool ForgetsTheEnd { get; set; }

    internal bool IgnoresDerivedUntil { get; set; }

    internal bool IgnoresOwnUntil { get; set; }

    internal bool BrakeHoldsOwnToo { get; set; }

    public bool AcceptsRestricted { get; set; }

    internal bool Reports { get; set; }

    /// <summary>How often the library asked whether this app reports: once per background round.</summary>
    internal int ReportsAsked { get; private set; }

    public bool ReportsHouseChanges
    {
        get
        {
            ReportsAsked++;
            return Reports;
        }
    }

    public bool HasOwnDoor { get; set; } = true;

    internal Dictionary<SignInOwnWay, SignInOwnWayState> Ways { get; } = [];

    public SignInOwnWayState OwnWay(SignInOwnWay way) =>
        Ways.TryGetValue(way, out var state) ? state : HasOwnDoor ? SignInOwnWayState.Open : SignInOwnWayState.Shut;

    /// <summary>What a way does despite a mark, or refuses despite none: the broken cases of the contract.</summary>
    internal (SignInOwnWay Way, bool Setting, bool Row)? OpenDespite { get; set; }

    internal SignInOwnWay? ShutWithoutMarks { get; set; }

    private (bool Setting, bool Row) _marks;

    public Task SetHouseMarksAsync(bool setting, bool row)
    {
        _marks = (setting, row);
        return Task.CompletedTask;
    }

    public Task<bool> OwnDoorAcceptsAsync(SignInOwnWay way)
    {
        var marked = _marks.Setting || _marks.Row;
        var accepted = !marked ? ShutWithoutMarks != way
            : OwnWay(way) != SignInOwnWayState.Shut || OpenDespite == (way, _marks.Setting, _marks.Row);
        return Task.FromResult(accepted);
    }

    internal bool ForgetsTheRestriction { get; set; }

    internal HashSet<Guid> Restricted { get; } = [];

    public Task<bool> IsRestrictedAsync(Guid sessionId) => Task.FromResult(Restricted.Contains(sessionId));

    public async Task<string?> AddRestrictedDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp)
    {
        var secret = await AddDerivedAsync(http, sessionId, endsAtLatestUtc, ownerStamp);
        if (secret is not null && !ForgetsTheRestriction)
        {
            Restricted.Add(sessionId);
        }

        return secret;
    }

    private bool Locked => _derivedFailures >= ProofTries;

    public ISignInAppSessions Sessions => this;

    public int SessionLimit => 4;

    public HttpContext NewRequest() => new DefaultHttpContext();

    public Task<Guid> OpenOwnAsync()
    {
        var row = new FakeAppSession(Guid.NewGuid(), false, Now, DateTime.MaxValue);
        Rows.Add(row);
        return Task.FromResult(row.Id);
    }

    public Task<bool> IsFreshAsync(Guid sessionId) =>
        Task.FromResult(DerivedAreFresh || (EmergencyIsFresh && Find(sessionId).Emergency)
            || Now - Rows.Single(row => row.Id == sessionId).ConfirmedUtc < FreshTime);

    public bool TakesProofOfHouse { get; set; }

    internal bool ConfirmsRestricted { get; set; }

    internal bool ConfirmsEnded { get; set; }

    internal bool ConfirmsNothing { get; set; }

    internal bool ConfirmsUndeclared { get; set; }

    internal bool ConfirmsAsPasskey { get; set; }

    internal bool ConfirmEndsLater { get; set; }

    internal bool HidesTheRestriction { get; set; }

    internal bool FindsAnySession { get; set; }

    private readonly HashSet<Guid> _byPasskey = [];

    public Task<bool> IsConfirmedByPasskeyAsync(Guid sessionId) => Task.FromResult(_byPasskey.Contains(sessionId));

    public Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken)
    {
        var named = (Presented(http) ?? (FindsAnySession ? Rows.Find(Active) : null)) is { } row && Active(row) ? row : null;
        return Task.FromResult(
            TakesProofOfHouse && named is not null
                ? new SignInAppSession(named.Id, !HidesTheRestriction && Restricted.Contains(named.Id))
                : null);
    }

    public Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc)
    {
        var row = Rows.Find(row => row.Id == sessionId && (ConfirmsEnded || Active(row)) && (ConfirmsRestricted || !Restricted.Contains(row.Id)));
        if (!(TakesProofOfHouse || ConfirmsUndeclared) || row is null)
        {
            return Task.FromResult(false);
        }

        row.ConfirmedUtc = ConfirmsNothing ? row.ConfirmedUtc : confirmedUtc;
        row.EndsUtc = ConfirmEndsLater ? row.EndsUtc.AddDays(1) : row.EndsUtc;
        if (ConfirmsAsPasskey)
        {
            _byPasskey.Add(sessionId);
        }

        return Task.FromResult(true);
    }

    public Task<DateTime> EndsAtAsync(Guid sessionId) =>
        Task.FromResult(ForgetsTheEnd || (ForgetsTheEmergencyEnd && Find(sessionId).Emergency) ? DateTime.MaxValue : Rows.Single(row => row.Id == sessionId).EndsUtc);

    public Task<bool> OwnSignInIsCheckedAsync() => Task.FromResult(!(BrakeHoldsOwnToo && Locked));

    public Task<bool> WrongProofIsCheckedAsync(Guid sessionId)
    {
        if (!Rows.Single(row => row.Id == sessionId).Derived)
        {
            return Task.FromResult(!(BrakeHoldsOwnToo && Locked));
        }

        var failures = BrakesPerSession ? _failuresBySession.GetValueOrDefault(sessionId) : _derivedFailures;
        if (failures >= ProofTries)
        {
            return Task.FromResult(false);
        }

        _derivedFailures++;
        _failuresBySession[sessionId] = failures + 1;
        return Task.FromResult(true);
    }

    public Task<string?> OwnerStampAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(Stamp);

    public Task<bool> HasSessionAsync(HttpContext http) => Task.FromResult(Presented(http) is { } row && Active(row));

    public Task<string?> AddDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp)
    {
        if (ownerStamp != Stamp)
        {
            return Task.FromResult<string?>(null);
        }

        var active = Rows.Where(row => Active(row) && !row.Emergency).ToList();
        if (active.Count >= SessionLimit)
        {
            var displaced = active.FirstOrDefault(row => row.Derived || DisplacesOwn);
            if (displaced is null)
            {
                return Task.FromResult<string?>(null);
            }

            displaced.Ended = true;
        }

        Rows.Add(new FakeAppSession(sessionId, true, Now, endsAtLatestUtc));
        return Task.FromResult<string?>(Secret);
    }

    public Task SignInDerivedAsync(HttpContext http, Guid sessionId, string secret) => HandOver(http, sessionId);

    public Task<bool> IsActiveAsync(Guid sessionId) => Task.FromResult(Rows.Any(row => row.Id == sessionId && Active(row)));

    public Task RevokeDerivedAsync(Guid sessionId) => End(row => row.Id == sessionId && (row.Derived || RevokesOwnById || (DerivedEndingEndsEmergency && row.Emergency)));

    public Task EndDerivedOpenedUntilAsync(DateTime untilUtc) =>
        End(row => (row.Derived || DerivedEndingEndsOwn) && (IgnoresDerivedUntil || row.OpenedUtc <= untilUtc));

    public Task EndOwnOpenedUntilAsync(DateTime untilUtc)
    {
        OwnEnds.Add(untilUtc);
        return End(row => !row.Derived && (!row.Emergency || OwnEndingEndsEmergency) && (IgnoresOwnUntil || row.OpenedUtc <= untilUtc));
    }

    public Task OwnSessionsKeptAsync(DateTime signalUtc)
    {
        Kept.Add(signalUtc);
        return Task.CompletedTask;
    }

    internal const string Cookie = "fake-session";

    public bool AcceptsEmergencyLink { get; set; }

    internal bool ComesFromHouse { get; set; } = true;

    internal bool RefusesEmergency { get; set; }

    internal bool MissesEmergencyEnd { get; set; }

    /// <summary>The next end of an emergency session throws, as a run that stops there.</summary>
    internal bool BreaksNextEmergencyEnd { get; set; }

    internal bool EmergencyIsFresh { get; set; }

    internal bool EmergencyIsUnrestricted { get; set; }

    internal bool EmergencyNeedsPlace { get; set; }

    internal bool EmergencyDisplacesOwn { get; set; }

    internal bool EmergencyAddsPasskey { get; set; }

    internal bool ForgetsTheEmergencyEnd { get; set; }

    internal bool EmergencyIgnoresStamp { get; set; }

    internal bool EmergencyIsNotTold { get; set; }

    internal bool DerivedEndingEndsEmergency { get; set; }

    internal bool EmergencyEndingEndsOwn { get; set; }

    internal bool OwnEndingEndsEmergency { get; set; }

    internal bool EmergencyOriginIsWrong { get; set; }

    internal bool ProofMakesEmergencyFresh { get; set; }

    internal bool EmergencyIsNotFound { get; set; }

    internal bool EmergencyCountsAsUnrestricted { get; set; }

    internal bool ShowsNoRoutes { get; set; }

    internal bool LeavesARouteOpen { get; set; }

    internal bool OwnSignInKeepsLinks { get; set; }

    /// <summary>Runs after the link is claimed and before the session is stored.</summary>
    internal Func<Task>? BeforeEmergencyIsStored { get; set; }

    internal List<DateTime> LinksCreated { get; } = [];

    private static readonly Endpoint Closed = Route("closed", KcRecoveryGateMetadata.Instance);

    private static readonly Endpoint ClosedToEmergencyOnly =
        Route("closed-to-emergency", KcRecoveryGateMetadata.Instance, KcRecoveryAllowedMetadata.ExceptEmergencyLink);

    public IEnumerable<Endpoint> Endpoints => ShowsNoRoutes
        ? []
        : [Closed, ClosedToEmergencyOnly, Route("open", KcRecoveryGateMetadata.Instance, KcRecoveryAllowedMetadata.Instance), Route("other")];

    public Task<bool> IsRefusedAsync(Guid sessionId, Endpoint endpoint) =>
        Task.FromResult(endpoint == Closed || (endpoint == ClosedToEmergencyOnly && !LeavesARouteOpen));

    public Task<string?> SignedInViaAsync(Guid sessionId) =>
        Task.FromResult<string?>(Find(sessionId).Emergency && !EmergencyOriginIsWrong ? SessionSignInWays.EmergencyLink : SessionSignInWays.Password);

    public Task<bool> IsFreshAfterRightProofAsync(Guid sessionId) =>
        Task.FromResult(!Find(sessionId).Emergency || ProofMakesEmergencyFresh);

    public Task<HttpContext> RequestWithAsync(Guid sessionId)
    {
        var http = NewRequest();
        http.Request.Headers.Cookie = $"{Cookie}={sessionId}";
        return Task.FromResult(http);
    }

    public Task<bool> OwnSignInEndsEmergencyLinksAsync() => Task.FromResult(!OwnSignInKeepsLinks);

    private static Endpoint Route(string name, params object[] metadata) =>
        new(_ => Task.CompletedTask, new EndpointMetadataCollection(metadata), name);

    public Task<bool> OwnerComesFromHouseAsync(CancellationToken cancellationToken) => Task.FromResult(ComesFromHouse);

    public Task EmergencyLinkCreatedAsync(DateTime createdUtc)
    {
        LinksCreated.Add(createdUtc);
        return Task.CompletedTask;
    }

    public async Task<string?> AddEmergencyAsync(HttpContext http, EmergencyLinkSession session, string ownerStamp)
    {
        await (BeforeEmergencyIsStored?.Invoke() ?? Task.CompletedTask);
        var own = Rows.Where(row => Active(row) && !row.Emergency && !row.Derived).ToList();
        if (RefusesEmergency || (ownerStamp != Stamp && !EmergencyIgnoresStamp) || (EmergencyNeedsPlace && own.Count >= SessionLimit))
        {
            return null;
        }

        if (EmergencyDisplacesOwn)
        {
            own[0].Ended = true;
        }

        Rows.Add(new FakeAppSession(session.Id, false, session.OpenedUtc, session.EndsUtc, emergency: true));
        if (!EmergencyIsUnrestricted)
        {
            Restricted.Add(session.Id);
        }

        return Secret;
    }

    public Task SignInEmergencyAsync(HttpContext http, Guid sessionId, string secret) => HandOver(http, sessionId);

    public Task<bool> IsEmergencyAsync(Guid sessionId) =>
        Task.FromResult(!EmergencyIsNotTold && Rows.Any(row => row.Id == sessionId && row.Emergency));

    public Task<Guid?> EmergencySessionOfAsync(HttpContext http) =>
        Task.FromResult(!EmergencyIsNotFound && Presented(http) is { Emergency: true } row && Active(row) ? row.Id : (Guid?)null);

    public Task<bool> HasUnrestrictedSessionAsync(HttpContext http) =>
        Task.FromResult(Presented(http) is { } row && Active(row) && (!Restricted.Contains(row.Id) || EmergencyCountsAsUnrestricted));

    public ValueTask<KcSessionRestriction> OfAsync(HttpContext http) =>
        ValueTask.FromResult(Presented(http) is not { } row || !Active(row) || !Restricted.Contains(row.Id) ? KcSessionRestriction.None
            : row.Emergency ? KcSessionRestriction.EmergencyLink
            : KcSessionRestriction.Recovery);

    /// <summary>What the app does on ending the session of an emergency link, before it ends it.</summary>
    internal Action? OnEmergencyEnd { get; set; }

    public Task RevokeEmergencyAsync(Guid sessionId)
    {
        OnEmergencyEnd?.Invoke();
        if (BreaksNextEmergencyEnd)
        {
            BreaksNextEmergencyEnd = false;
            throw new InvalidOperationException("The run stops here.");
        }

        return MissesEmergencyEnd ? Task.CompletedTask : End(row => row.Id == sessionId && (row.Emergency || EmergencyEndingEndsOwn));
    }

    public Task<bool> MayAddPasskeyAsync(Guid sessionId) => Task.FromResult(EmergencyAddsPasskey || !Restricted.Contains(sessionId));

    private FakeAppSession Find(Guid id) => Rows.Single(row => row.Id == id);

    private FakeAppSession? Presented(HttpContext http) =>
        Guid.TryParse(http.Request.Cookies[Cookie], out var id) ? Rows.FirstOrDefault(row => row.Id == id) : null;

    private static Task HandOver(HttpContext http, Guid sessionId)
    {
        http.Response.Cookies.Append(Cookie, sessionId.ToString());
        return Task.CompletedTask;
    }

    private bool Active(FakeAppSession row) => !row.Ended && Now < row.EndsUtc;

    private Task End(Func<FakeAppSession, bool> which)
    {
        foreach (var row in Rows.Where(which))
        {
            row.Ended = true;
        }

        return Task.CompletedTask;
    }
}
