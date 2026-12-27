// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The optional body of creating a code: the sections the link shall get.</summary>
public sealed class AppLinkCodeRequest
{
    public List<string?>? Sections { get; init; }

    /// <summary>With the own proof on: whoever redeems the code may also sign the owner in. Ignored otherwise.</summary>
    public bool SignIn { get; init; }

    /// <summary>Which app the code is for, one of the offered ones; without it the connection gets no detail meant for one app.</summary>
    public string? AppKind { get; init; }
}
