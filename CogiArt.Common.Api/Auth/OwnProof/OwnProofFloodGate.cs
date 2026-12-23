// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Web;

namespace CogiArt.Common.Api.Auth.OwnProof;

/// <summary>The flood limit of the proven routes, counted apart from the one of the session routes.</summary>
public sealed class OwnProofFloodGate : IDisposable
{
    public KcAuthFloodGate Gate { get; } = new();

    public void Dispose() => Gate.Dispose();
}
