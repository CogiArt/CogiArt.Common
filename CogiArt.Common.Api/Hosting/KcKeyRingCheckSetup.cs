// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// What an app tells <see cref="KcKeyRingCheckCommandLine"/> beside its Data Protection setup: its hosting mode and key ring folder, its
/// database, and rules of its own.
/// </summary>
public sealed class KcKeyRingCheckSetup
{
    /// <summary>
    /// The library's options, filled by the same methods as for a start. Read are <see cref="Hosting"/> and the purposes under which the
    /// areas store their secrets (<c>Llm</c>, <c>Auth</c>, <c>McpClient</c> and <c>AppLink.SecretPurpose</c>): what is stored under
    /// them has to open. An area without a purpose is not looked at.
    /// </summary>
    public CogiArtCommonOptions Common { get; } = new();

    /// <summary>The app sets the mode and <see cref="KcHostingOptions.KeyRingPath"/>, the same way as for its start.</summary>
    public KcHostingOptions Hosting => Common.Hosting;

    /// <summary>The app's database, asked for the stored secrets and, when the key ring holds no key, for anything protected. Blank
    /// makes that answer "unknown".</summary>
    public string? ConnectionString { get; set; }

    /// <summary>Rules of the app for its key ring, asked in the server mode only: one text per problem, never printed. Must not write.</summary>
    public Func<IServiceProvider, IReadOnlyCollection<string>>? FindOwnProblems { get; set; }
}
