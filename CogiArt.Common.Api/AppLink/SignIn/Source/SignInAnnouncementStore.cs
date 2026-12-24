// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The announced requests for a proof, in memory: a restart voids them. Each lives as long as an attempt and is used up by one answer of
/// the owner; a link has at most <see cref="SignInLimits.MaxAnnouncementsPerLink"/>, its oldest giving way.
/// </summary>
public sealed class SignInAnnouncementStore
{
    private readonly Lock _gate = new();
    private readonly List<SignInAnnouncement> _announced = [];

    /// <param name="linkId">The link the announcement came over</param>
    /// <param name="attemptId">The attempt at the linked app</param>
    /// <param name="verifierHash">The hash its request has to carry</param>
    /// <param name="nowUtc">The present moment</param>
    public void Add(Guid linkId, Guid attemptId, string verifierHash, DateTime nowUtc)
    {
        lock (_gate)
        {
            Expire(nowUtc);
            _announced.RemoveAll(entry => entry.LinkId == linkId && entry.AttemptId == attemptId);
            if (_announced.Count(entry => entry.LinkId == linkId) >= SignInLimits.MaxAnnouncementsPerLink)
            {
                _announced.RemoveAt(_announced.FindIndex(entry => entry.LinkId == linkId));
            }

            _announced.Add(new SignInAnnouncement(linkId, attemptId, verifierHash, nowUtc));
        }
    }

    /// <returns>True when exactly this request was announced and not answered yet</returns>
    public bool Contains(SignInRequest request, DateTime nowUtc)
    {
        lock (_gate)
        {
            Expire(nowUtc);
            return _announced.Exists(entry => Fits(entry, request));
        }
    }

    /// <returns>True for the one caller that used the announcement up</returns>
    public bool TryTake(SignInRequest request, DateTime nowUtc)
    {
        lock (_gate)
        {
            Expire(nowUtc);
            return _announced.RemoveAll(entry => Fits(entry, request)) > 0;
        }
    }

    private static bool Fits(SignInAnnouncement entry, SignInRequest request) =>
        entry.LinkId == request.LinkId && entry.AttemptId == request.AttemptId
        && string.Equals(entry.VerifierHash, request.VerifierHash, StringComparison.Ordinal);

    private void Expire(DateTime nowUtc) =>
        _announced.RemoveAll(entry => !SignInLimits.IsWithin(entry.AnnouncedUtc, nowUtc, SignInLimits.AttemptLifetime));
}
