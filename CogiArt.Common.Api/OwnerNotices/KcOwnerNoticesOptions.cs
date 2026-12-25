// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>
/// The library's own way of telling the owner about security: it keeps the notices in a table and the app shows them on its page. Off
/// by default; an app that registers its own <see cref="IOwnerSecurityNotices"/> leaves it off.
/// </summary>
public sealed class KcOwnerNoticesOptions
{
    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.OwnerNotices.Enabled must be set in the AddCogiArtCommon callback.";

    public const string NotEnabledMessage =
        "The owner notices are off: set options.OwnerNotices.Enabled = true in the AddCogiArtCommon callback.";

    public const string OwnImplementationMessage =
        "The owner notices are on (CogiArtCommonOptions.OwnerNotices.Enabled = true) and the app registers an IOwnerSecurityNotices of " +
        "its own: only one of them would be told. Remove one.";

    public bool Enabled { get; set; }
}
