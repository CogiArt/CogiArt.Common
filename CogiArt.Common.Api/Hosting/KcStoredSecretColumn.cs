// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Hosting;

/// <summary>A column in which the library stores a secret protected by the app's key ring.</summary>
/// <param name="Table">The table</param>
/// <param name="Name">The column</param>
/// <param name="Purpose">The Data Protection purpose the app chose for it; blank when the app does not use the area</param>
internal sealed record KcStoredSecretColumn(string Table, string Name, Func<CogiArtCommonOptions, string> Purpose);
