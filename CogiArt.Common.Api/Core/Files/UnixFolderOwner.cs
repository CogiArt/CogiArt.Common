// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CogiArt.Common.Api.Core.Files;

/// <summary>Whether a folder belongs to the account that runs this process; .NET names no owner outside Windows.</summary>
[UnsupportedOSPlatform("windows")]
internal static class UnixFolderOwner
{
    private const string LibC = "libc";
    private const int CurrentFolder = -100;
    private const int DoNotFollowLinks = 0x100;
    private const uint OwnerField = 0x8;
    private const int AnswerBytes = 256;
    // The answer has the same layout on every processor: the fields given, then the owner.
    private const int GivenFieldsOffset = 0;
    private const int OwnerOffset = 20;

    internal static bool IsThisAccount(string path)
    {
        if (OperatingSystem.IsLinux())
        {
            var answer = new byte[AnswerBytes];
            return ReadStatus(CurrentFolder, path, DoNotFollowLinks, OwnerField, answer) == 0
                && (BitConverter.ToUInt32(answer, GivenFieldsOffset) & OwnerField) != 0
                && BitConverter.ToUInt32(answer, OwnerOffset) == EffectiveUser();
        }

        // Elsewhere only the owner may set the rights again; the administrator may too, so nothing is known for that account.
        if (Environment.IsPrivilegedProcess)
        {
            return false;
        }

        try
        {
            File.SetUnixFileMode(path, File.GetUnixFileMode(path));
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [DllImport(LibC, EntryPoint = "statx", SetLastError = true)]
    private static extern int ReadStatus(
        int folder, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, uint fields, [Out] byte[] answer);

    [DllImport(LibC, EntryPoint = "geteuid")]
    private static extern uint EffectiveUser();
}
