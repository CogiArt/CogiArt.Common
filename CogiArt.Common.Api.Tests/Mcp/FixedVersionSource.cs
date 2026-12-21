// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Mcp;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// A version source with a fixed answer, standing in for the entry assembly.
/// </summary>
/// <param name="version">The version it reports; null for "none readable"</param>
internal sealed class FixedVersionSource(string? version) : IMcpServerVersionSource
{
    public string? Version { get; } = version;
}
