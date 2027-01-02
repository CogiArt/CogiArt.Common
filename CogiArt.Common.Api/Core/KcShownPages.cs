// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// The names of the pages that can be shown on request, by role: the server's side of the one list in the UI library
/// (KC_SHOWN_PAGES), which holds the address of each. A test of the library holds the two together.
/// </summary>
public static class KcShownPages
{
    public static IReadOnlyList<KcShownPage> All { get; } =
    [
        new("listen", "overview"), new("listen", "notes"), new("listen", "messages"), new("listen", "mailboxes"), new("listen", "settings"), new("listen", "profile"),
        new("write", "overview"), new("write", "drafts"), new("write", "filed"), new("write", "settings"), new("write", "profile"),
        new("conduct", "overview"), new("conduct", "memory"), new("conduct", "settings"), new("conduct", "settings-ai"), new("conduct", "settings-apps"), new("conduct", "settings-speech"), new("conduct", "profile"), new("conduct", "about-me"),
        new("research", "overview"), new("research", "ask"), new("research", "settings"), new("research", "profile"),
    ];

    /// <returns>True for a role and name of the list, both exact</returns>
    public static bool Holds(string role, string name) => All.Contains(new KcShownPage(role, name));
}
