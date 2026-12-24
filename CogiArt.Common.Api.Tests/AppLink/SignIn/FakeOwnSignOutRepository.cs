// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;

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
        _state = new SignInOwnSignOutState { LinkId = linkId, AppliedUtc = appliedUtc };
        return Task.CompletedTask;
    }

    public Task<bool> TryMoveAsync(DateTime expectedAppliedUtc, SignInOwnSignOutState next)
    {
        if (_state is null || _state.LinkId != next.LinkId || _state.AppliedUtc != expectedAppliedUtc)
        {
            return Task.FromResult(false);
        }

        _state = Copy(next);
        return Task.FromResult(true);
    }

    private static SignInOwnSignOutState Copy(SignInOwnSignOutState state) =>
        new() { LinkId = state.LinkId, AppliedUtc = state.AppliedUtc, OwnEndedUtc = state.OwnEndedUtc, KeptUtc = state.KeptUtc };
}
