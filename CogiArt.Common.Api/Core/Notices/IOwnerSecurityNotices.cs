// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>
/// Tells the owner, in the app's own way, about an event of <see cref="OwnerSecurityNoticeKind"/>; no other change of the access is told
/// here. Optional: the app registers its implementation. Without one nothing is told; the sign-in log names a connected app and a moved
/// address, but not a connection root made. The library calls it after the change is stored, in a scope of its own, and goes on after
/// 5 seconds. The implementation stores the notice as open and returns at once, and the running app sends it: to return means stored,
/// not delivered. A command of root is a process of its own, without the app's bot or timers, and may end before a slow app has stored
/// the notice.
/// </summary>
public interface IOwnerSecurityNotices
{
    /// <param name="id">Names the notice; the same id is told once</param>
    /// <param name="kind">What happened</param>
    /// <param name="name">The app or service it is about, or the value the kind names: text from outside that may hold anything, also an address: show it
    /// in quotation marks and never as a link</param>
    /// <param name="occurredUtc">When it happened</param>
    Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc);
}
