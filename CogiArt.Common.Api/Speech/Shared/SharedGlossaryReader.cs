// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Speech.Glossary;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>The names a linked app takes from its source. They come on top of the own list; for the same term the source wins.</summary>
/// <param name="content">The shared content the app holds</param>
public sealed class SharedGlossaryReader(IAppLinkSharedContent content)
{
    public async Task<IReadOnlyList<SharedGlossaryEntry>> ReadAsync(CancellationToken cancellationToken) =>
        Parse(await content.ReadAsync(AppLinkProtocol.SpeechGlossarySection, cancellationToken)) ?? [];

    /// <returns>The list the recognition uses: the source's names first, then the own ones of other terms</returns>
    public async Task<IReadOnlyList<SpeechGlossaryEntry>> MergeAsync(
        IReadOnlyList<SpeechGlossaryEntry> own, CancellationToken cancellationToken)
    {
        var shared = await ReadAsync(cancellationToken);
        if (shared.Count == 0)
        {
            return own;
        }

        var terms = shared.Select(entry => entry.Term).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. shared.Select(entry => new SpeechGlossaryEntry { Term = entry.Term, Mishearings = [.. entry.Mishearings] }),
            .. own.Where(entry => !terms.Contains(entry.Term)),
        ];
    }

    /// <returns>Null when the content is not an acceptable name list</returns>
    public static IReadOnlyList<SharedGlossaryEntry>? Parse(byte[]? bytes)
    {
        if (bytes is null)
        {
            return null;
        }

        try
        {
            var entries = JsonSerializer.Deserialize<List<SharedGlossaryEntry?>>(bytes, AppLinkJson.Options);
            return entries is { Count: <= SpeechGlossaryLimits.MaxOwnEntries } && entries.All(IsAcceptable)
                ? entries.Select(entry => Cleaned(entry!)).ToList()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsAcceptable(SharedGlossaryEntry? entry) =>
        entry is { Term: not null, Mishearings: not null }
        && IsName(entry.Term)
        && entry.Mishearings.Count <= SpeechGlossaryLimits.MaxMishearings
        && entry.Mishearings.All(IsName);

    private static SharedGlossaryEntry Cleaned(SharedGlossaryEntry entry) =>
        entry with { Term = Clean(entry.Term), Mishearings = entry.Mishearings.Select(Clean).ToList() };

    private static string Clean(string text) => TextSanitizer.CleanName(text, SpeechGlossaryLimits.MaxTermLength);

    private static bool IsName(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= SpeechGlossaryLimits.MaxTermLength && Clean(text).Length > 0;
}
