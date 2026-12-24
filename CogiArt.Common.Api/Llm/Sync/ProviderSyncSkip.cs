// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

public enum ProviderSyncSkip
{
    NoKey = 0,
    BudgetExhausted = 1,
    ProviderError = 2,
    Unreachable = 3,
    TestLimitReached = 4,
    ChangedDuringSync = 5,
    KeyRejected = 6,
    DestinationNotApproved = 7,
    AddressNotAllowed = 8,
    ProviderResting = 9,
}
