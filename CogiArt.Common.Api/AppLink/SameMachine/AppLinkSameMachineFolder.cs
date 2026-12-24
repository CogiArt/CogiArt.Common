// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core.Files;

namespace CogiArt.Common.Api.AppLink.SameMachine;

/// <summary>
/// The one folder in the user profile where an app on the source's computer leaves a secret for the source to read. Its name carries no
/// app name, since every app of the user shares it. A file is 80 bytes: the secret of one fetch, the link it was written for and a mark of
/// the app that wrote it, by which that app recognises what it left behind after a crash. "The same computer" means exactly the same user
/// profile; an administrator or another program of this user is not held off. A folder or file that is a link, and on Unix a folder that
/// others may enter, is not used. A foreign
/// program the user connects in both directions can pose as the same link.
/// </summary>
/// <param name="root">The folder; anything but a full path switches the proof off</param>
public sealed class AppLinkSameMachineFolder
{
    private const int SecretBytes = 32;
    private const int IdBytes = 32;
    private const int LinkBytes = 16;
    private const int MarkOffset = SecretBytes + LinkBytes;
    private const int FileBytes = MarkOffset + 32;
    private const UnixFileMode OthersModes = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
        | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
    private const string IdPattern = "^[0-9a-f]{64}$";

    private static readonly string[] DefaultSegments = ["CogiArt", "same-machine"];

    private readonly string root;

    private readonly Func<string, Stream> createFile;

    internal AppLinkSameMachineFolder(string root, Func<string, Stream>? createFile = null)
    {
        this.root = root;
        this.createFile = createFile ?? KcUserOnly.CreateFile;
    }

    internal static AppLinkSameMachineFolder OfTheUser()
    {
        var profile = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new(Path.IsPathFullyQualified(profile) ? Path.Combine([profile, .. DefaultSegments]) : string.Empty);
    }

    /// <summary>Removes what this app left behind earlier and writes the file of one fetch.</summary>
    /// <param name="appName">The app's name; only its hash is stored</param>
    /// <param name="linkId">The link the fetch belongs to</param>
    /// <returns>Null when the folder cannot be used</returns>
    internal AppLinkSameMachineChallenge? Create(string appName, Guid linkId)
    {
        if (!Path.IsPathFullyQualified(root))
        {
            return null;
        }

        var mark = SHA256.HashData(Encoding.UTF8.GetBytes(appName));
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(IdBytes));
        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        var path = Path.Combine(root, id);
        var created = false;
        try
        {
            KcUserOnly.CreateFolder(root);
            if (!IsOwnFolder())
            {
                return null;
            }

            RemoveLeftovers(mark);
            using var stream = createFile(path);
            created = true;
            stream.Write(secret);
            stream.Write(linkId.ToByteArray());
            stream.Write(mark);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (created)
            {
                Remove(path);
            }

            return null;
        }

        return new AppLinkSameMachineChallenge(id, secret, path);
    }

    /// <param name="id">The name the linked app sent; nothing but 64 hex digits is looked up</param>
    /// <param name="linkId">The link the request came over</param>
    /// <returns>The secret, or null when there is no plain file of the fixed length by that name, written for this link</returns>
    internal byte[]? Read(string id, Guid linkId) =>
        Path.IsPathFullyQualified(root) && Regex.IsMatch(id, IdPattern) && IsOwnFolder()
            && ReadFile(Path.Combine(root, id)) is { } content
            && content.AsSpan(SecretBytes, LinkBytes).SequenceEqual(linkId.ToByteArray())
            ? content[..SecretBytes]
            : null;

    private bool IsOwnFolder()
    {
        try
        {
            var folder = new DirectoryInfo(root);
            return folder.Exists && !folder.Attributes.HasFlag(FileAttributes.ReparsePoint)
                && (OperatingSystem.IsWindows() || (folder.UnixFileMode & OthersModes) == 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void Remove(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // The length is asked before the file is opened: a pipe or device reports none, and opening one could block.
    private static byte[]? ReadFile(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint) || file.Length != FileBytes)
            {
                return null;
            }

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var content = new byte[FileBytes];
            return stream.ReadAtLeast(content, FileBytes, throwOnEndOfStream: false) == FileBytes && stream.ReadByte() < 0
                ? content
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void RemoveLeftovers(byte[] mark)
    {
        var oldest = DateTime.UtcNow - AppLinkLimits.SameMachineLeftoverAge;
        foreach (var path in Directory.EnumerateFiles(root))
        {
            if (Regex.IsMatch(Path.GetFileName(path), IdPattern) && File.GetLastWriteTimeUtc(path) < oldest
                && ReadFile(path) is { } content && content.AsSpan(MarkOffset).SequenceEqual(mark))
            {
                Remove(path);
            }
        }
    }
}
