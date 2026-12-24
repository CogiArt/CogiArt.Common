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
}
