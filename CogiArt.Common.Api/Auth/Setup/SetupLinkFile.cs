// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Files;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// The page on this computer that takes the browser to the setup link (<c>LocalApp.SetupLinkFile</c>, local mode only), see
/// <see cref="KcRedirectPage"/>. It is removed after the setup, when the code is replaced and at every start.
/// </summary>
/// <param name="options">Names the file; without it there is none</param>
public sealed class SetupLinkFile(IOptions<CogiArtCommonOptions> options)
{
    /// <summary>The full path; null when the app has none or runs in the server mode.</summary>
    public string? FullPath => options.Value is { Hosting.IsServer: false, LocalApp.SetupLinkFile: { Length: > 0 } path } ? Path.GetFullPath(path) : null;

    /// <returns>False when another account may write to the folder</returns>
    internal bool HasOwnFolder() => KcRedirectPage.HasOwnFolder(FullPath!);

    /// <param name="address">The whole address of the setup link</param>
    internal Task WriteAsync(string address) => KcRedirectPage.WriteAsync(FullPath!, address);

    internal void Remove() => KcRedirectPage.Remove(FullPath);
}
