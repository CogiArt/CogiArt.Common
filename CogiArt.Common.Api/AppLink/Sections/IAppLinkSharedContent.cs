// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>
/// The shared content a linked app holds, for the services whose own values it lies over. Null means the app's own values apply.
/// </summary>
public interface IAppLinkSharedContent
{
    Task<byte[]?> ReadAsync(string section, CancellationToken cancellationToken);
}
