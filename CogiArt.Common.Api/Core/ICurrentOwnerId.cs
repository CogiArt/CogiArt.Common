// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Names the owner whose settings a request reads or writes. An app with one owner per installation keeps the default
/// <see cref="SingleOwnerId"/>; an app with several members returns the id from the session.
/// </summary>
public interface ICurrentOwnerId
{
    int Value { get; }
}
