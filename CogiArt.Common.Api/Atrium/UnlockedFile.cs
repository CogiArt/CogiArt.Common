// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Reads a file without taking a file lock (the same pattern as Atrium's UnlockedFile). On Linux, .NET takes an flock on every file
/// it opens by path, so anyone who can open a file can make such a read fail by locking it. A handle from open(2) is not locked by
/// .NET. Elsewhere the file is opened as usual and a failed read is tried again a few times, because replacing the file can disturb
/// a read for a moment.
/// </summary>
internal static class UnlockedFile
{
    public const int ReadAttempts = 5;

    private static readonly TimeSpan RetryPause = TimeSpan.FromMilliseconds(20);

    private const string LibC = "libc";
    private const int OpenReadOnly = 0;
    private const int OpenCloseOnExec = 0x80000;
    private const int PermissionDeniedByPolicy = 1;
    private const int NoSuchEntry = 2;
    private const int Interrupted = 4;
    private const int PermissionDenied = 13;

    /// <param name="path">Absolute path of the file.</param>
    public static string ReadAllText(string path) => ReadAllText(path, Thread.Sleep);

    /// <param name="path">Absolute path of the file.</param>
    /// <param name="pause">Waits between two attempts; not used on Linux.</param>
    public static string ReadAllText(string path, Action<TimeSpan> pause)
    {
        if (OperatingSystem.IsLinux())
        {
            return Content(new FileStream(Open(path), FileAccess.Read));
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return Content(File.OpenRead(path));
            }
            catch (IOException) when (attempt < ReadAttempts)
            {
                pause(RetryPause);
            }
        }
    }

    private static string Content(FileStream stream)
    {
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static SafeFileHandle Open(string path)
    {
        while (true)
        {
            var descriptor = OpenDescriptor(path, OpenReadOnly | OpenCloseOnExec);
            if (descriptor >= 0)
            {
                return new SafeFileHandle(descriptor, ownsHandle: true);
            }

            var error = Marshal.GetLastPInvokeError();
            if (error != Interrupted)
            {
                throw Failure(path, error);
            }
        }
    }

    private static Exception Failure(string path, int error)
    {
        var message = $"Cannot open '{path}': {Marshal.GetPInvokeErrorMessage(error)}";
        return error switch
        {
            NoSuchEntry => new FileNotFoundException(message, path),
            PermissionDenied or PermissionDeniedByPolicy => new UnauthorizedAccessException(message),
            _ => new IOException(message),
        };
    }

    [DllImport(LibC, EntryPoint = "open", SetLastError = true)]
    private static extern int OpenDescriptor([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
}
