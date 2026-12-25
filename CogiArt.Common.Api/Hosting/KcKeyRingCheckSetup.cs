// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// What an app tells <see cref="KcKeyRingCheckCommandLine"/> beside its Data Protection setup: its hosting mode and key ring folder, its
/// database, and rules of its own.
/// </summary>
public sealed class KcKeyRingCheckSetup
{
    /// <summary>The app sets the mode and <see cref="KcHostingOptions.KeyRingPath"/>, the same way as for its start.</summary>
    public KcHostingOptions Hosting { get; } = new();

    /// <summary>The app's database, asked only when the key ring holds no key. Blank makes that answer "unknown".</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Rules of the app for its key ring, asked in the server mode only: one text per problem, never printed. Must not write.</summary>
    public Func<IServiceProvider, IReadOnlyCollection<string>>? FindOwnProblems { get; set; }
}
