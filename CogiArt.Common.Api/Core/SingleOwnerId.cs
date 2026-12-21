// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// The default owner of an installation with one owner: the row id 1, as both Klacks apps store their one owner account.
/// </summary>
public sealed class SingleOwnerId : ICurrentOwnerId
{
    public const int OwnerId = 1;

    public int Value => OwnerId;
}
