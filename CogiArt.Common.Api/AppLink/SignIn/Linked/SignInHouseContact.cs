// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Counts the background questions the source left unanswered in a row. Questions and not time: a computer that slept did not ask.
/// </summary>
public sealed class SignInHouseContact
{
    private static readonly int Limit = (int)(SignInLimits.HouseSilence / SignInLimits.HouseQuestionInterval);

    private readonly Lock _gate = new();
    private Guid _linkId;
    private int _unanswered;

    /// <param name="linkId">The link asked over; another one starts anew</param>
    /// <param name="answered">True when the source answered</param>
    /// <returns>True when the first unanswered question lies the whole time of <see cref="SignInLimits.HouseSilence"/> back</returns>
    public bool IsSilent(Guid linkId, bool answered)
    {
        lock (_gate)
        {
            _unanswered = answered ? 0 : linkId == _linkId ? Math.Min(_unanswered, Limit) + 1 : 1;
            _linkId = linkId;
            return _unanswered > Limit;
        }
    }
}
