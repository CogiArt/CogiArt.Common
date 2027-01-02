// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// The note of an app that its link had the right to the values for replacing when the house last answered. It is an empty row among the
/// shared sections, never holds a value, and goes with the link.
/// </summary>
/// <param name="store">The shared sections of the app</param>
/// <param name="linkId">The link the note is for; one of an earlier link does not count</param>
internal sealed class HouseMaskMark(IAppLinkSharedSectionStore store, Guid linkId)
{
    private readonly string _tag = linkId.ToString();

    internal async Task<bool> IsSetAsync(CancellationToken cancellationToken) =>
        (await store.ListAsync(cancellationToken)).Any(row => row.Section == AboutMeMaskSection.Name && row.Tag == _tag);

    internal async Task SetAsync(bool isAllowed, CancellationToken cancellationToken)
    {
        if (await IsSetAsync(cancellationToken) == isAllowed)
        {
            return;
        }

        if (isAllowed)
        {
            await store.SaveAsync(new AppLinkSharedSection { Section = AboutMeMaskSection.Name, Tag = _tag }, cancellationToken);
        }
        else
        {
            await store.RemoveAsync(AboutMeMaskSection.Name, cancellationToken);
        }
    }
}
