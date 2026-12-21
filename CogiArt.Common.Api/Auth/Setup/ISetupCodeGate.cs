// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// The one-time setup code: while no owner exists the first setup must name it (server mode always, local mode with
/// <c>Auth.RequireSetupCode</c>). Without a required code nothing is issued, written, accepted or deleted.
/// </summary>
public interface ISetupCodeGate
{
    bool IsRequired { get; }

    /// <summary>Keeps a valid code still in the file, otherwise writes a new one (file only; the log names the way to the link).</summary>
    void Issue();

    /// <summary>Replaces a code older than the maximum age.</summary>
    void RenewIfExpired();

    /// <summary>Compares a candidate in constant time; wrong candidates count towards the block.</summary>
    SetupCodeVerdict Verify(string? candidate);

    /// <summary>Forgets the code and deletes its file; never throws.</summary>
    void Retire();
}