// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Outcome of reading the registry: the document, or the reason there is none. A missing file means Atrium is not installed.
/// </summary>
/// <param name="Document">The registry, null when it could not be used.</param>
/// <param name="Problem">Why it could not be used, null when it could.</param>
public sealed record AtriumRegistryReadResult(AtriumRegistryDocument? Document, string? Problem)
{
    public const string NotInstalledProblem = "Atrium is not installed on this computer.";
    public const string RemovedProblem = "Atrium was removed from this computer; its data was kept.";

    public bool IsUsable => Document is not null;
}
