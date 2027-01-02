// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Llm.Masking;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// The values an app gets only to replace them on the way to a cloud model. One section with its own name, so an app that is given a
/// kind for this purpose still cannot ask for the kind itself.
/// </summary>
/// <param name="kinds">What the asking app is given for this purpose</param>
/// <param name="reader">The owner's details</param>
internal sealed class AboutMeMaskSection(IReadOnlyList<AboutMeKind> kinds, IOwnerAboutMeReader reader) : IAppLinkSectionSource
{
    internal const string Name = "me-mask";

    private static readonly FrozenDictionary<AboutMeKind, LlmMaskKind> MaskKinds = new Dictionary<AboutMeKind, LlmMaskKind>
    {
        [AboutMeKind.CallName] = LlmMaskKind.Name,
        [AboutMeKind.FirstName] = LlmMaskKind.Name,
        [AboutMeKind.LastName] = LlmMaskKind.Name,
        [AboutMeKind.Street] = LlmMaskKind.Address,
        [AboutMeKind.PostalCode] = LlmMaskKind.Address,
        [AboutMeKind.Phone] = LlmMaskKind.Phone,
    }.ToFrozenDictionary();

    public string Section => Name;

    /// <returns>Whether a kind can be given for replacing: one that tells who the owner is or how to reach them</returns>
    internal static bool CanMask(AboutMeKind kind) => MaskKinds.ContainsKey(kind);

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken)
    {
        var entries = new List<AboutMeMaskEntry>();
        foreach (var kind in kinds)
        {
            var values = await reader.ReadAsync(kind, cancellationToken);
            entries.AddRange(values.Select(value => new AboutMeMaskEntry { Kind = MaskKinds[kind].ToString(), Value = WithoutLabel(kind, value) }));
        }

        return entries.Count == 0 ? null : JsonSerializer.SerializeToUtf8Bytes(entries);
    }

    /// <returns>The values of an answer; a kind a newer house names counts as a number or identifier</returns>
    internal static IReadOnlyList<LlmMaskValue> Parse(byte[]? content) => content is null
        ? []
        : (JsonSerializer.Deserialize<List<AboutMeMaskEntry>>(content) ?? [])
            .Select(entry => new LlmMaskValue(
                Enum.TryParse<LlmMaskKind>(entry.Kind, out var kind) && Enum.IsDefined(kind) ? kind : LlmMaskKind.Reference, entry.Value))
            .ToList();

    private static string WithoutLabel(AboutMeKind kind, string value)
    {
        var label = AboutMeKinds.Labelled(kind) ? value.IndexOf(AboutMeKinds.LabelSeparator, StringComparison.Ordinal) : -1;
        return label < 0 ? value : value[(label + AboutMeKinds.LabelSeparator.Length)..];
    }
}
