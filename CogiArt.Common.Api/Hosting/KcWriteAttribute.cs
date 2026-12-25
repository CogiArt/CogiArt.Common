// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>States the kind of a writing route: on a controller or an action, or as metadata of an endpoint (of several the strictest counts: own page, program, ordinary).</summary>
/// <param name="kind">Who may call it</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class KcWriteAttribute(KcWriteKind kind) : Attribute
{
    public KcWriteKind Kind { get; } = kind;
}
