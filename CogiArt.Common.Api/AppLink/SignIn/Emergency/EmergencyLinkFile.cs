// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Files;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The page on this computer that takes the browser to an emergency link (<c>AppLink.EmergencyLinkFile</c>, local mode only), see
/// <see cref="KcRedirectPage"/>. It is removed after the use, after the link's lifetime and at every start.
/// </summary>
/// <param name="options">Names the file; without it there is none</param>
/// <param name="time">The clock</param>
public sealed class EmergencyLinkFile(IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    /// <summary>The full path; null when the app has none or runs in the server mode.</summary>
    public string? FullPath => options.Value is { Hosting.IsServer: false, AppLink.EmergencyLinkFile: { Length: > 0 } path } ? Path.GetFullPath(path) : null;

    /// <returns>False when another account may write to the folder</returns>
    internal bool HasOwnFolder() => KcRedirectPage.HasOwnFolder(FullPath!);

    /// <param name="address">The whole address of the link</param>
    internal Task WriteAsync(string address) => KcRedirectPage.WriteAsync(FullPath!, address);

    /// <param name="onlyExpired">Leaves the file of a link that may still be open</param>
    internal void Remove(bool onlyExpired = false) =>
        KcRedirectPage.Remove(FullPath, onlyExpired ? time.GetUtcNow().UtcDateTime - EmergencyLinkRules.LinkLifetime : null);
}
