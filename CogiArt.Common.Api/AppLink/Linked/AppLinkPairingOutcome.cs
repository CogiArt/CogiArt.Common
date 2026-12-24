// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>How the pairing by root ended on the app's side.</summary>
public enum AppLinkPairingOutcome
{
    Paired = 0,
    NoReturnOrigin = 1,
    CodeNotValid = 2,
    CodeRefused = 3,
    SourceUnreachable = 4,
    SourceAnswerNotValid = 5,

    /// <summary>The house accepted the code, but its settings could not be taken over; the link was removed again.</summary>
    NotApplied = 6,

    /// <summary>Another connect wrote the link while the pairing ran; nothing was attested.</summary>
    ChangedMeanwhile = 7,

    /// <summary>The house offered the code for another return origin than this app sends; the earlier link stays.</summary>
    ReturnOriginDiffers = 8,

    /// <summary>The database is older than the program: nothing was asked of the house, its code is still open.</summary>
    NotUpgraded = 9,
}
