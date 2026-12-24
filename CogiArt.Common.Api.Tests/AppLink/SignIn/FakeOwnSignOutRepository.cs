// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The sign-out state in memory, with the same compare-and-set rule as the stored one.</summary>
internal sealed class FakeOwnSignOutRepository : ISignInOwnSignOutRepository
{
    private SignInOwnSignOutState? _state;

    public Task<SignInOwnSignOutState?> ReadAsync() => Task.FromResult(_state is null
        ? null
        : new SignInOwnSignOutState { LinkId = _state.LinkId, AppliedUtc = _state.AppliedUtc, OwnEndedUtc = _state.OwnEndedUtc });

    public Task StartAsync(Guid linkId, DateTime appliedUtc)
    {
        _state = new SignInOwnSignOutState { LinkId = linkId, AppliedUtc = appliedUtc };
        return Task.CompletedTask;
    }

    public Task<bool> TryMoveAsync(Guid linkId, DateTime expectedAppliedUtc, DateTime appliedUtc, DateTime? ownEndedUtc)
    {
        if (_state is null || _state.LinkId != linkId || _state.AppliedUtc != expectedAppliedUtc)
        {
            return Task.FromResult(false);
        }

        _state.AppliedUtc = appliedUtc;
        _state.OwnEndedUtc = ownEndedUtc;
        return Task.FromResult(true);
    }
}
