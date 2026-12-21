// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// One registered app.
/// </summary>
/// <param name="Id">App id.</param>
/// <param name="Database">Database name of the app.</param>
/// <param name="Role">Database role of the app.</param>
/// <param name="SttClient">Client name at the speech service.</param>
/// <param name="Models">Speech models the app needs.</param>
public sealed record AtriumAppEntry(string Id, string Database, string Role, string SttClient, IReadOnlyList<string> Models);
