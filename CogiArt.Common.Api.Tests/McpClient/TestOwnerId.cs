// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// An owner id a test can switch, to act as another owner.
/// </summary>
internal sealed class TestOwnerId : ICurrentOwnerId
{
    public int Value { get; set; } = 1;
}
