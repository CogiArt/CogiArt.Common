// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

public enum ModelTestErrorKind
{
    Timeout = 0,
    Unauthorized = 1,
    RateLimited = 2,
    BadAnswer = 3,
    Unreachable = 4,
    Other = 5,
    DestinationNotApproved = 6,
    AddressNotAllowed = 7,
    ProviderResting = 8,
}