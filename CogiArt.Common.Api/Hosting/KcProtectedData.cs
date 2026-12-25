// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>What <see cref="KcProtectedDataCheck"/> found out about a database.</summary>
public enum KcProtectedData
{
    /// <summary>It could not be found out (no connection, a missing right, a timeout). Never to be read as "nothing there".</summary>
    Unknown,

    /// <summary>Positively nothing: the database does not exist, has no tables, or every place for protected data is empty.</summary>
    None,

    /// <summary>The database has an owner or at least one protected value, so it needs the keys it was written with.</summary>
    Present,
}
