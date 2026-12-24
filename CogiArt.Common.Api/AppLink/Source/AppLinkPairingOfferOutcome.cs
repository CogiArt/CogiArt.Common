// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>Why the house offered a pairing or did not.</summary>
public enum AppLinkPairingOfferOutcome
{
    Created = 0,
    InvalidName = 1,
    InvalidReturnOrigin = 2,
    ReturnOriginTaken = 3,
    Unavailable = 4,
}
