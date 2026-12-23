// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>The outcome of a step of the second factor.</summary>
public enum SecondFactorResult
{
    Done = 0,
    Refused = 1,
    Locked = 2,
    CodeMissing = 3,
    NotPossible = 4,
    NoPendingEnrolment = 5,
    CodeUsed = 6,
}