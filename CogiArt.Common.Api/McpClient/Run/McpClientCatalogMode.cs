// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// How the catalogue is built: <see cref="Refresh"/> lists the tools of every enabled connection first (drift is stored before the
/// catalogue is built), <see cref="Stored"/> uses what was stored at the last check.
/// </summary>
public enum McpClientCatalogMode
{
    Refresh = 0,
    Stored = 1,
}
