// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Notices;

/// <summary>
/// Tells the owner about something that happened to the app's security, in the app's own way. Optional: the app registers its
/// implementation; without one only the sign-in log says it. The library calls it after the change is stored. A command of root is a
/// process of its own, without the app's bot or timers: the implementation stores the notice as open and returns at once, and the
/// running app sends it.
/// </summary>
public interface IOwnerSecurityNotices
{
    /// <param name="id">Names the notice; the same id is told once</param>
    /// <param name="kind">What happened</param>
    /// <param name="name">The app or service it is about: text from outside, for display only, never an address, a code or a key</param>
    /// <param name="occurredUtc">When it happened</param>
    Task NoticeAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime occurredUtc);
}
