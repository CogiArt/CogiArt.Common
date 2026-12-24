// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

public enum ModelListOutcome
{
    Listed = 0,
    NoKey = 1,
    Unreachable = 2,
    ProviderError = 3,
    KeyRejected = 4,
    DestinationNotApproved = 5,
    AddressNotAllowed = 6,
    ProviderResting = 7,
}
