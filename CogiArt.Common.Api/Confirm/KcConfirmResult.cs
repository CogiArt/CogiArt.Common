// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// What became of a yes: done, not done because the thing is another one by now, or not done because it is no longer open, or not done
/// because something needed for it cannot be reached just now.
/// </summary>
public enum KcConfirmResult
{
    Done,
    Changed,
    Gone,
    Unavailable,
}
