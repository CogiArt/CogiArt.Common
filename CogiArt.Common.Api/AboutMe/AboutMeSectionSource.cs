// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Offers one detail as a section of its own, so a linked app gets no more than it asks for.</summary>
/// <param name="detail">The detail</param>
/// <param name="reader">The app's details</param>
public sealed class AboutMeSectionSource(AboutMeField detail, IOwnerAboutMeReader reader) : IAppLinkSectionSource
{
    public AboutMeField Field => detail;

    public string Section => AboutMeFields.Section(detail);

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken) =>
        await reader.ReadAsync(detail, cancellationToken) is { Length: > 0 } value ? Encoding.UTF8.GetBytes(value) : null;
}
