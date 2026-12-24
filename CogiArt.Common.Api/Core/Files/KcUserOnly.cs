// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.AccessControl;
using System.Security.Principal;

namespace CogiArt.Common.Api.Core.Files;

/// <summary>Creates files and folders that only the current user can read, from the first moment on.</summary>
internal static class KcUserOnly
{
    private const int WriteBufferBytes = 4096;

    private const FileSystemRights WritingRights = FileSystemRights.CreateFiles | FileSystemRights.CreateDirectories | FileSystemRights.Delete
        | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;

    /// <param name="path">The file; it must not exist yet</param>
    internal static FileStream CreateFile(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new FileStream(path, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
            });
        }

        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl, AccessControlType.Allow));
        return new FileInfo(path).Create(
            FileMode.CreateNew, FileSystemRights.FullControl, FileShare.None, WriteBufferBytes, FileOptions.None, security);
    }

    /// <param name="path">An existing folder</param>
    /// <returns>True when it is no link, belongs to the current account and only that one (on Windows also the system and the administrators) may write to it</returns>
    internal static bool OnlyThisAccountWrites(string path)
    {
        var folder = new DirectoryInfo(path);
        if (!folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return false;
        }

        if (!OperatingSystem.IsWindows())
        {
            return (folder.UnixFileMode & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) == 0 && UnixFolderOwner.IsThisAccount(folder.FullName);
        }

        var security = folder.GetAccessControl(AccessControlSections.Access | AccessControlSections.Owner);
        return IsTrusted(security.GetOwner(typeof(SecurityIdentifier)))
            && security.GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>()
                .All(rule => rule.AccessControlType == AccessControlType.Deny || rule.PropagationFlags.HasFlag(PropagationFlags.InheritOnly)
                    || (rule.FileSystemRights & WritingRights) == 0 || IsTrusted(rule.IdentityReference));
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static bool IsTrusted(IdentityReference? account) =>
        account is SecurityIdentifier sid
        && (sid == WindowsIdentity.GetCurrent().User || sid.IsWellKnown(WellKnownSidType.LocalSystemSid)
            || sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid));

    /// <param name="path">The folder; an existing one is left as it is</param>
    internal static void CreateFolder(string path)
    {
        if (Directory.Exists(path))
        {
            return;
        }

        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        new DirectoryInfo(path).Create(security);
    }
}
