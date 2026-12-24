// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Files;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The page on this computer that takes the browser to an emergency link (<c>AppLink.EmergencyLinkFile</c>, local mode only), so that the
/// link is on no command line and in no output. Always written anew, readable by the current account alone, and removed after the use,
/// after the link's lifetime and at every start.
/// </summary>
/// <param name="options">Names the file; without it there is none</param>
/// <param name="time">The clock</param>
public sealed class EmergencyLinkFile(IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    private const string PageFormat =
        "<!doctype html><meta charset=\"utf-8\"><meta name=\"referrer\" content=\"no-referrer\"><meta http-equiv=\"refresh\" content=\"0;url={0}\">";

    /// <summary>The full path; null when the app has none or runs in the server mode.</summary>
    public string? FullPath => options.Value is { Hosting.IsServer: false, AppLink.EmergencyLinkFile: { Length: > 0 } path } ? Path.GetFullPath(path) : null;

    /// <summary>Creates the folder for this account alone when it is missing.</summary>
    /// <returns>False when another account may write to the folder, which could then put its own page in place of this one</returns>
    internal bool HasOwnFolder()
    {
        var folder = Path.GetDirectoryName(FullPath!)!;
        KcUserOnly.CreateFolder(folder);
        return KcUserOnly.OnlyThisAccountWrites(folder);
    }

    /// <param name="address">The whole address of the link</param>
    internal async Task WriteAsync(string address)
    {
        var path = FullPath!;
        File.Delete(path);
        await using var writer = new StreamWriter(KcUserOnly.CreateFile(path));
        await writer.WriteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, PageFormat, HtmlEncoder.Default.Encode(address)));
    }

    /// <summary>Removes the file; one that cannot be removed now goes with the next round.</summary>
    /// <param name="onlyExpired">Leaves the file of a link that may still be open</param>
    internal void Remove(bool onlyExpired = false)
    {
        try
        {
            if (FullPath is { } path && File.Exists(path)
                && (!onlyExpired || File.GetLastWriteTimeUtc(path) <= time.GetUtcNow().UtcDateTime - EmergencyLinkRules.LinkLifetime))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
