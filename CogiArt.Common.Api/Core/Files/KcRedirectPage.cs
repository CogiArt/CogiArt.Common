// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Encodings.Web;

namespace CogiArt.Common.Api.Core.Files;

/// <summary>
/// A page on this computer that takes the browser to an address with a one-time value, so that the value is on no command line and in no
/// output. Always written anew and readable by the current account alone.
/// </summary>
internal static class KcRedirectPage
{
    private const string PageFormat =
        "<!doctype html><meta charset=\"utf-8\"><meta name=\"referrer\" content=\"no-referrer\"><meta http-equiv=\"refresh\" content=\"0;url={0}\">";

    /// <summary>Creates the folder for this account alone when it is missing.</summary>
    /// <param name="path">The full path of the page</param>
    /// <returns>False when another account may write to the folder, which could then put its own page in place of this one</returns>
    internal static bool HasOwnFolder(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        KcUserOnly.CreateFolder(folder);
        return KcUserOnly.OnlyThisAccountWrites(folder);
    }

    /// <param name="path">The full path of the page</param>
    /// <param name="address">The whole address</param>
    internal static async Task WriteAsync(string path, string address)
    {
        File.Delete(path);
        await using var writer = new StreamWriter(KcUserOnly.CreateFile(path));
        await writer.WriteAsync(string.Format(CultureInfo.InvariantCulture, PageFormat, HtmlEncoder.Default.Encode(address)));
    }

    /// <summary>Removes the page; one that cannot be removed now goes with the next round.</summary>
    /// <param name="path">The full path; null for none</param>
    /// <param name="writtenUntilUtc">Leaves a page written later; null removes every one</param>
    internal static void Remove(string? path, DateTime? writtenUntilUtc = null)
    {
        try
        {
            if (path is not null && File.Exists(path) && (writtenUntilUtc is null || File.GetLastWriteTimeUtc(path) <= writtenUntilUtc))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
