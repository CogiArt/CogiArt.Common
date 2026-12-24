// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core.Files;

namespace CogiArt.Common.Api.AppLink.SameMachine;

/// <summary>
/// The one folder in the user profile where an app on the source's computer leaves a secret for the source to read. Its name carries no
/// app name, since every app of the user shares it. A file is 64 bytes: the secret of one fetch and a mark of the app that wrote it, by
/// which that app recognises what it left behind after a crash.
/// </summary>
/// <param name="root">The folder; anything but a full path switches the proof off</param>
public sealed class AppLinkSameMachineFolder
{
    private const int SecretBytes = 32;
    private const int IdBytes = 32;
    private const int FileBytes = SecretBytes + 32;
    private const string IdPattern = "^[0-9a-f]{64}$";

    private static readonly string[] DefaultSegments = ["CogiArt", "same-machine"];

    private readonly string root;

    internal AppLinkSameMachineFolder(string root) => this.root = root;

    internal static AppLinkSameMachineFolder OfTheUser()
    {
        var profile = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new(Path.IsPathFullyQualified(profile) ? Path.Combine([profile, .. DefaultSegments]) : string.Empty);
    }

    /// <summary>Removes what this app left behind earlier and writes the file of one fetch.</summary>
    /// <param name="appName">The app's name; only its hash is stored</param>
    /// <returns>Null when the folder cannot be used</returns>
    internal AppLinkSameMachineChallenge? Create(string appName)
    {
        if (!Path.IsPathFullyQualified(root))
        {
            return null;
        }

        var mark = SHA256.HashData(Encoding.UTF8.GetBytes(appName));
        var id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(IdBytes));
        var secret = RandomNumberGenerator.GetBytes(SecretBytes);
        var path = Path.Combine(root, id);
        try
        {
            KcUserOnly.CreateFolder(root);
            RemoveLeftovers(mark);
            using var stream = KcUserOnly.CreateFile(path);
            stream.Write(secret);
            stream.Write(mark);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return new AppLinkSameMachineChallenge(id, secret, path);
    }

    /// <param name="id">The name the linked app sent; nothing but 64 hex digits is looked up</param>
    /// <returns>The secret, or null when there is no plain file of the fixed length by that name</returns>
    internal byte[]? Read(string id) =>
        Path.IsPathFullyQualified(root) && Regex.IsMatch(id, IdPattern) && ReadFile(Path.Combine(root, id)) is { } content
            ? content[..SecretBytes]
            : null;

    // The length is asked before the file is opened: a pipe or device reports none, and opening one could block.
    private static byte[]? ReadFile(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.LinkTarget is not null || file.Length != FileBytes)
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
                && ReadFile(path) is { } content && content.AsSpan(SecretBytes).SequenceEqual(mark))
            {
                File.Delete(path);
            }
        }
    }
}
