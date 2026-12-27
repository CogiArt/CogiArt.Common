// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// Offers one kind as a section of its own, so a linked app gets no more than it asks for. Several values stand on a line each.
/// </summary>
/// <param name="detail">The kind</param>
/// <param name="reader">The app's facts</param>
public sealed class AboutMeSectionSource(AboutMeKind detail, IOwnerAboutMeReader reader) : IAppLinkSectionSource
{
    public AboutMeKind Kind => detail;

    public string Section => AboutMeKinds.Section(detail);

    public async Task<byte[]?> ReadAsync(CancellationToken cancellationToken) =>
        await reader.ReadAsync(detail, cancellationToken) is { Count: > 0 } values
            ? Encoding.UTF8.GetBytes(string.Join('\n', values))
            : null;
}
