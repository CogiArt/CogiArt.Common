// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Speech.Glossary;

namespace CogiArt.Common.Api.Speech.Shared;

/// <summary>Offers the owner's own names to linked apps.</summary>
/// <param name="repository">The app's name list</param>
public sealed class SpeechGlossarySectionSource(ISpeechGlossaryRepository repository) : IAppLinkSectionSource
{
    public string Section => AppLinkProtocol.SpeechGlossarySection;

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken) =>
        JsonSerializer.SerializeToUtf8Bytes(
            (await repository.ListAsync(cancellationToken))
                .Select(entry => new SharedGlossaryEntry(entry.Term, entry.Mishearings))
                .ToList(),
            AppLinkJson.Options);
}
