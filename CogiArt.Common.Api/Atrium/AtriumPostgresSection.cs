// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// PostgreSQL section of the registry: where the shared server listens.
/// </summary>
/// <param name="Major">Major version of the running cluster.</param>
/// <param name="Version">Full server version.</param>
/// <param name="Port">TCP port of the cluster on the local machine.</param>
/// <param name="PendingMajor">Set while a newer major is postponed.</param>
public sealed record AtriumPostgresSection(int Major, string Version, int Port, AtriumPendingMajor? PendingMajor = null);
