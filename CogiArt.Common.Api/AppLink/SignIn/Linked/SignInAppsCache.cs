// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The last answer about the other apps, in memory and for a short time, so that opening pages does not ask the source each time. An
/// answer belongs to one link and is not used for another; an empty one is kept too, so an older source is not asked with every page.
/// </summary>
/// <param name="time">The clock</param>
public sealed class SignInAppsCache(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private volatile Held? _held;

    public SignInAppList? Find(Guid linkId) =>
        _held is { } held && held.LinkId == linkId && SignInLimits.IsWithin(held.ReadUtc, Now(), Lifetime) ? held.Apps : null;

    public void Keep(Guid linkId, SignInAppList apps) => _held = new Held(linkId, apps, Now());

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private sealed record Held(Guid LinkId, SignInAppList Apps, DateTime ReadUtc);
}
