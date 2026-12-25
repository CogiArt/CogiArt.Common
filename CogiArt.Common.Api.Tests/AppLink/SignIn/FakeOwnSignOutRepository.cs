// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The sign-out state in memory, with the same compare-and-set rule as the stored one.</summary>
internal sealed class FakeOwnSignOutRepository : ISignInOwnSignOutRepository
{
    private SignInOwnSignOutState? _state;

    public Task<SignInOwnSignOutState?> ReadAsync() => Task.FromResult(_state is null
        ? null
        : Copy(_state));

    public Task StartAsync(Guid linkId, DateTime appliedUtc)
    {
        _state = new SignInOwnSignOutState
        {
            LinkId = linkId, AppliedUtc = appliedUtc, ChangeHouseName = _state?.ChangeHouseName, ChangeNoticeId = _state?.ChangeNoticeId,
            ChangeNoticeUtc = _state?.ChangeNoticeUtc,
        };
        return Task.CompletedTask;
    }

    public Task<bool> TryMoveAsync(DateTime expectedAppliedUtc, SignInOwnSignOutState next)
    {
        if (_state is null || _state.LinkId != next.LinkId || _state.AppliedUtc != expectedAppliedUtc)
        {
            return Task.FromResult(false);
        }

        _state.AppliedUtc = next.AppliedUtc;
        _state.OwnEndedUtc = next.OwnEndedUtc;
        _state.KeptUtc = next.KeptUtc;
        return Task.FromResult(true);
    }

    public Task<bool> TryFollowCredentialsAsync(Guid linkId, long? expected, long version, SignInHouseNotice? notice)
    {
        if (_state is null || _state.LinkId != linkId || _state.CredentialVersion != expected)
        {
            return Task.FromResult(false);
        }

        _state.CredentialVersion = version;
        if (notice is not null)
        {
            _state.ChangeHouseName = notice.HouseName;
            _state.ChangeNoticeId = notice.NoticeId;
            _state.ChangeNoticeUtc = notice.OccurredUtc;
        }

        return Task.FromResult(true);
    }

    public Task MarkSilentAsync(Guid linkId, string houseName, OwnerSecurityNoticeKind kind, DateTime sinceUtc) =>
        throw new NotSupportedException();

    public Task<bool> ChangeTriedAsync(Guid noticeId, DateTime triedUtc) => throw new NotSupportedException();

    public Task EndToldAsync(Guid noticeId) => throw new NotSupportedException();

    public Task ChangeToldAsync(Guid noticeId) => throw new NotSupportedException();

    public Task SilenceToldAsync(Guid noticeId) => throw new NotSupportedException();

    public Task BackToldAsync(Guid noticeId) => throw new NotSupportedException();

    private static SignInOwnSignOutState Copy(SignInOwnSignOutState state) =>
        new()
        {
            LinkId = state.LinkId, AppliedUtc = state.AppliedUtc, OwnEndedUtc = state.OwnEndedUtc, KeptUtc = state.KeptUtc,
            CredentialVersion = state.CredentialVersion, ChangeHouseName = state.ChangeHouseName, ChangeNoticeId = state.ChangeNoticeId,
            ChangeNoticeUtc = state.ChangeNoticeUtc,
        };
}
