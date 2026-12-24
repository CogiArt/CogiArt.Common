// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.PairTool;

/// <summary>One of the two programs as the caller names it.</summary>
/// <param name="Name">What messages call it</param>
/// <param name="Program">The program to start</param>
/// <param name="Arguments">Its own arguments, before the switch of the pairing</param>
/// <param name="Folder">The folder it runs in, where an app looks for its settings</param>
internal sealed record PairingSide(string Name, string Program, IReadOnlyList<string> Arguments, string Folder);
