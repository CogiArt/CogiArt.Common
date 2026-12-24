// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The steps that raise the owner's credential version.</summary>
public enum CredentialChange
{
    SignedOutEverywhere,
    SignedOutEverywhereAtHouse,
    OtherSessionsEnded,
    NewPassword,
    AuthenticatorSetUp,
    AuthenticatorRemoved,
    NewRecoveryCodes,
}
