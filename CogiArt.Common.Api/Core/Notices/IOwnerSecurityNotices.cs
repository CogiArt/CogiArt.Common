// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>
/// Tells the owner, in the app's own way, about one of the three events of <see cref="OwnerSecurityNoticeKind"/>; no other change of the
/// access is told here. Optional: the app registers its implementation; without one only the sign-in log says it. The library calls it
/// after the change is stored, in a scope of its own, and goes on after 5 seconds. A command of root is a
/// process of its own, without the app's bot or timers: the implementation stores the notice as open and returns at once, and the
/// running app sends it.
/// </summary>
public interface IOwnerSecurityNotices
{
    /// <param name="id">Names the notice; the same id is told once</param>
    /// <param name="kind">What happened</param>
    /// <param name="name">The app or service it is about: text from outside that may hold anything, also an address: show it
    /// in quotation marks and never as a link</param>
    /// <param name="occurredUtc">When it happened</param>
    Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc);
}
