// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// The part of atrium.json an app needs to find the shared services. Fields the app does not need are not read.
/// </summary>
/// <param name="SchemaVersion">Registry schema version.</param>
/// <param name="AtriumVersion">Version of the installed Atrium.</param>
/// <param name="Postgres">The shared database server.</param>
/// <param name="Stt">The speech service, null when not installed.</param>
/// <param name="Apps">Registered apps.</param>
/// <param name="Backup">Backup state.</param>
/// <param name="Removed">True after Atrium removed itself and kept its data.</param>
public sealed record AtriumRegistryDocument(
    int SchemaVersion,
    string AtriumVersion,
    AtriumPostgresSection Postgres,
    AtriumSttSection? Stt,
    IReadOnlyList<AtriumAppEntry> Apps,
    AtriumBackupSection Backup,
    bool Removed = false);
