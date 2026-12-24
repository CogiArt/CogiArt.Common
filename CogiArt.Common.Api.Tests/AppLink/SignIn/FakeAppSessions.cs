// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>An app with sessions of its own, in memory; the switches break one rule of the contract each.</summary>
internal sealed class FakeAppSessions : ISignInAppSessions, ISignInAppSessionsHarness
{
    /// <summary>The app's own session of a request, in place of its cookie.</summary>
    internal const string Header = "X-Test-App-Session";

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
        Task.FromResult(DerivedAreFresh || Now - Rows.Single(row => row.Id == sessionId).ConfirmedUtc < FreshTime);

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

    public HttpContext RequestOf(Guid sessionId)
    {
        var request = new DefaultHttpContext();
        request.Request.Headers[Header] = sessionId.ToString();
        return request;
    }

    public Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken)
    {
        var named = Guid.TryParse(http.Request.Headers[Header], out var id)
            ? Rows.Find(row => row.Id == id && Active(row))
            : FindsAnySession ? Rows.Find(Active) : null;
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
        Task.FromResult(ForgetsTheEnd ? DateTime.MaxValue : Rows.Single(row => row.Id == sessionId).EndsUtc);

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

    public Task<bool> HasSessionAsync(HttpContext http) => Task.FromResult(false);

    public Task<string?> AddDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp)
    {
        if (ownerStamp != Stamp)
        {
            return Task.FromResult<string?>(null);
        }

        var active = Rows.Where(row => Active(row)).ToList();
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

    public Task SignInDerivedAsync(HttpContext http, Guid sessionId, string secret) => Task.CompletedTask;

    public Task<bool> IsActiveAsync(Guid sessionId) => Task.FromResult(Rows.Any(row => row.Id == sessionId && Active(row)));

    public Task RevokeDerivedAsync(Guid sessionId) => End(row => row.Id == sessionId && (row.Derived || RevokesOwnById));

    public Task EndDerivedOpenedUntilAsync(DateTime untilUtc) =>
        End(row => (row.Derived || DerivedEndingEndsOwn) && (IgnoresDerivedUntil || row.OpenedUtc <= untilUtc));

    public Task EndOwnOpenedUntilAsync(DateTime untilUtc)
    {
        OwnEnds.Add(untilUtc);
        return End(row => !row.Derived && (IgnoresOwnUntil || row.OpenedUtc <= untilUtc));
    }

    public Task OwnSessionsKeptAsync(DateTime signalUtc)
    {
        Kept.Add(signalUtc);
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
