// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.LocalApps;

/// <summary>Another app that may be installed for this account.</summary>
/// <param name="Name">Its <see cref="KcLocalAppOptions.Name"/></param>
/// <param name="ShownName">The name in messages</param>
/// <param name="DataFolder">Its data folder: when it exists without a state file, the app is of an older version</param>
/// <param name="StateFolder">
/// Where its state file lies when it runs under another account, such as a Windows service: a folder its installer made, which only that
/// account and the administrators write to and this account reads. Null for the common folder of this account.
/// </param>
public sealed record KcLocalKnownApp(string Name, string ShownName, string DataFolder, string? StateFolder = null);
