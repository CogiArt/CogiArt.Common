// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>The result of checking a password against the stored hash.</summary>
public enum OwnerPasswordCheck
{
    Wrong = 0,
    Correct = 1,
    CorrectRehashNeeded = 2,
}