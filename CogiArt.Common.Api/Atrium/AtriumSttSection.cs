// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Speech service section of the registry.
/// </summary>
/// <param name="Version">Version of the speech service.</param>
/// <param name="Port">Local port.</param>
/// <param name="Url">Base address apps use (the registry value, never a built-in default).</param>
public sealed record AtriumSttSection(string Version, int Port, string Url);
