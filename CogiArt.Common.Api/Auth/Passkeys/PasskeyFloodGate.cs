// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Web;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>The flood limit of the challenges, counted apart from those of the session routes and of the proofs.</summary>
public sealed class PasskeyFloodGate : IDisposable
{
    public KcAuthFloodGate Gate { get; } = new();

    public void Dispose() => Gate.Dispose();
}
