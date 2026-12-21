// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The data-path part of the server-mode start check (fail closed): every name in <see cref="KcHostingOptions.RequiredDataPaths"/> must
/// be set in <see cref="KcHostingOptions.DataPaths"/>, and every set data path and the key ring folder must be absolute (a relative path
/// would land in the working directory) and lie outside the app's own folders (its content root and the folder of its binaries), which an
/// update replaces, and must not contain them (an update or a clean-up of the data would hit the app). Links are resolved in every
/// component of both sides (<see cref="KcPathComparison.Resolve"/>).
/// </summary>
public static class KcDataPathCheck
{
    public const string MissingDataPathProblemFormat = "Hosting.DataPaths:{0} must be set in the server mode.";
    public const string RelativeDataPathProblemFormat = "Hosting.DataPaths:{0} must be an absolute path in the server mode.";
    public const string DataPathInsideAppProblemFormat =
        "Hosting.DataPaths:{0} must lie outside the app's folders (content root and binaries), also through a link, and must not contain them in the server mode.";
    public const string KeyRingInsideAppProblem =
        "Hosting.KeyRingPath must lie outside the app's folders (content root and binaries), also through a link, and must not contain them in the server mode.";

    /// <param name="hosting">The hosting options</param>
    /// <param name="appFolders">The app's own folders: content root and the folder of its binaries</param>
    public static IReadOnlyList<string> FindProblems(KcHostingOptions hosting, IReadOnlyList<string> appFolders)
    {
        var problems = new List<string>();
        foreach (var name in hosting.RequiredDataPaths.Where(name => hosting.DataPath(name) is null))
        {
            problems.Add(Problem(MissingDataPathProblemFormat, name));
        }

        foreach (var (name, path) in hosting.DataPaths.Where(entry => !string.IsNullOrWhiteSpace(entry.Value)))
        {
            if (!KcAbsolutePath.IsAbsolute(path))
            {
                problems.Add(Problem(RelativeDataPathProblemFormat, name));
            }
            else if (IsInside(path!, appFolders))
            {
                problems.Add(Problem(DataPathInsideAppProblemFormat, name));
            }
        }

        if (KcAbsolutePath.IsAbsolute(hosting.KeyRingPath) && IsInside(hosting.KeyRingPath!, appFolders))
        {
            problems.Add(KeyRingInsideAppProblem);
        }

        return problems;
    }

    private static bool IsInside(string path, IReadOnlyList<string> appFolders) =>
        appFolders.Where(folder => !string.IsNullOrWhiteSpace(folder))
            .Any(folder => KcPathComparison.IsSameOrBelow(path, folder) || KcPathComparison.IsSameOrBelow(folder, path));

    internal static string Problem(string format, string name) => string.Format(CultureInfo.InvariantCulture, format, name);
}
