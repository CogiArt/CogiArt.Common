// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>One session of <see cref="FakeAppSessions"/>.</summary>
internal sealed class FakeAppSession(Guid id, bool derived, DateTime openedUtc, DateTime endsUtc, bool emergency = false)
{
    internal Guid Id { get; } = id;

    internal bool Derived { get; } = derived;

    internal bool Emergency { get; } = emergency;

    internal DateTime OpenedUtc { get; } = openedUtc;

    internal DateTime EndsUtc { get; set; } = endsUtc;

    internal bool Ended { get; set; }

    /// <summary>When the owner last proved password and code; a derived session starts without.</summary>
    internal DateTime ConfirmedUtc { get; set; } = DateTime.UnixEpoch;
}
