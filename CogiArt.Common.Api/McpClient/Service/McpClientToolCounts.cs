// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// How many tools of a connection are accepted, new (never accepted), changed since acceptance, gone from the server or unusable.
/// </summary>
public sealed record McpClientToolCounts(int Accepted, int New, int Changed, int Gone, int Unusable);
