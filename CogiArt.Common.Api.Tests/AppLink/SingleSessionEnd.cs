// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The steps that end one session on purpose and leave the owner's credential version.</summary>
public enum SingleSessionEnd
{
    SignedOut,
    EndedFromLinkedApp,
}
