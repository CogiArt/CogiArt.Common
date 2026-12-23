// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// The rights of a link, one per section: chosen when its code is created, stored as a list and checked at every fetch. A section
/// this app does not offer is refused, and nothing is added to an existing link later.
/// </summary>
internal static class AppLinkSections
{
    private const char Separator = ',';

    /// <summary>The list to store, or null when the choice names an unknown section or leaves out the providers, the base of a link.</summary>
    /// <param name="requested">The owner's choice; null takes what a link gets without one</param>
    /// <param name="offersPicture">Whether this app has a profile picture to share</param>
    internal static string? Grant(IReadOnlyList<string?>? requested, bool offersPicture)
    {
        string[] offered = offersPicture
            ? [AppLinkProtocol.AiProvidersSection, AppLinkProtocol.ProfilePictureSection]
            : [AppLinkProtocol.AiProvidersSection];
        if (requested is null)
        {
            return string.Join(Separator, offered);
        }

        var known = requested.All(section => section is not null && offered.Contains(section, StringComparer.Ordinal));
        return known && requested.Contains(AppLinkProtocol.AiProvidersSection, StringComparer.Ordinal)
            ? string.Join(Separator, offered.Where(section => requested.Contains(section, StringComparer.Ordinal)))
            : null;
    }

    internal static bool Allows(string allowed, string section) => allowed.Split(Separator).Contains(section, StringComparer.Ordinal);
}
