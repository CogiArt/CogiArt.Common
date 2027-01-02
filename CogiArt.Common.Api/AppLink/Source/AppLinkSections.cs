// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// The rights of a link, one per section: chosen when its code is created, stored as a list and checked at every fetch. A code
/// without a choice grants the providers only, a section this app does not offer is refused, and the rights the owner can add to
/// or take from an existing link are the shared settings (<see cref="Shared"/>) here and, on its own route, the sign-in right; each
/// change rewrites its own entries and keeps the others.
/// </summary>
internal static class AppLinkSections
{
    private const char Separator = ',';
    private const char KindSeparator = '+';
    private const string MaskingPrefix = AboutMeMaskSection.Name + ":";

    /// <summary>The sections of shared settings, the ones behind the one tick of the owner.</summary>
    private static readonly string[] Shared =
        [AppLinkProtocol.ProfileSection, AppLinkProtocol.SpeechSection, AppLinkProtocol.SpeechGlossarySection];

    /// <summary>The list to store, or null when the choice names an unknown section or leaves out the providers, the base of a link.</summary>
    /// <param name="requested">The owner's choice; null grants the providers only</param>
    /// <param name="sections">The sections this app offers besides the providers</param>
    internal static string? Grant(IReadOnlyList<string?>? requested, IEnumerable<string> sections)
    {
        if (requested is null)
        {
            return AppLinkProtocol.AiProvidersSection;
        }

        string[] offered = [AppLinkProtocol.AiProvidersSection, .. sections];
        var known = requested.All(section => section is not null && offered.Contains(section, StringComparer.Ordinal));
        return known && requested.Contains(AppLinkProtocol.AiProvidersSection, StringComparer.Ordinal)
            ? string.Join(Separator, offered.Where(section => requested.Contains(section, StringComparer.Ordinal)))
            : null;
    }

    /// <summary>The sections of shared settings among the offered ones.</summary>
    internal static IReadOnlyList<string> SharedAmong(IEnumerable<string> sections) =>
        sections.Where(section => Shared.Contains(section, StringComparer.Ordinal)).ToList();

    /// <summary>The sections of shared settings a stored list grants.</summary>
    internal static IReadOnlyList<string> SharedOf(string allowed) => SharedAmong(allowed.Split(Separator));

    /// <summary>The stored list with the shared settings added (the offered ones) or taken (all of them); other entries stay.</summary>
    internal static string WithShared(string allowed, IEnumerable<string> offered, bool share)
    {
        var entries = allowed.Split(Separator);
        var next = share
            ? entries.Concat(SharedAmong(offered).Except(entries, StringComparer.Ordinal))
            : entries.Except(Shared, StringComparer.Ordinal);
        return string.Join(Separator, next);
    }

    /// <summary>The stored list with the sign-in right added.</summary>
    internal static string WithSignIn(string allowed) => string.Join(Separator, allowed, AllowedSectionSignInRight.Section);

    /// <summary>The stored list with the right to the values for replacing set to these kinds, or taken without any; other entries stay.</summary>
    internal static string WithMasking(string allowed, IReadOnlyList<AboutMeKind> kinds)
    {
        var others = allowed.Split(Separator).Where(entry => !entry.StartsWith(MaskingPrefix, StringComparison.Ordinal));
        return string.Join(
            Separator, kinds.Count == 0 ? others : others.Append(MaskingPrefix + string.Join(KindSeparator, kinds.Select(AboutMeKinds.Key))));
    }

    /// <summary>The kinds the owner confirmed for replacing, among those the app is listed for now: a kind an update adds waits for a confirmation.</summary>
    internal static IReadOnlyList<AboutMeKind> MaskingOf(string allowed, IReadOnlyList<AboutMeKind> listed)
    {
        var confirmed = allowed.Split(Separator).FirstOrDefault(entry => entry.StartsWith(MaskingPrefix, StringComparison.Ordinal))?[MaskingPrefix.Length..]
            .Split(KindSeparator) ?? [];
        return listed.Where(kind => confirmed.Contains(AboutMeKinds.Key(kind), StringComparer.Ordinal)).ToList();
    }

    internal static IReadOnlyList<string> Entries(string allowed) => allowed.Split(Separator);

    internal static bool Allows(string allowed, string section) => allowed.Split(Separator).Contains(section, StringComparer.Ordinal);

    /// <summary>
    /// The right a section needs: an about-me section travels with the right of the profile and the conversation retention with the
    /// right of the providers, so no link needs a new code.
    /// </summary>
    internal static string RightOf(string section) => section switch
    {
        AppLinkProtocol.ConversationRetentionSection => AppLinkProtocol.AiProvidersSection,
        _ when AboutMeKinds.IsSection(section) => AppLinkProtocol.ProfileSection,
        _ => section,
    };
}
