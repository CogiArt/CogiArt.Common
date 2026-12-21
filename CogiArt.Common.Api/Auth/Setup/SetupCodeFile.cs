// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// The setup code at rest: the code file and the temporary file the gate writes it through. Deleting removes both, so no copy of the code
/// is left after the setup or a reset. Reading returns the shown form (groups) or null.
/// </summary>
public static class SetupCodeFile
{
    /// <summary>Deletes the code file and its temporary file; never throws. True when neither exists afterwards.</summary>
    /// <param name="codeFile">The setup code file</param>
    public static bool TryDelete(string codeFile)
    {
        var files = new[] { codeFile, codeFile + SetupCodeRules.TemporaryFileSuffix };
        try
        {
            foreach (var file in files.Where(File.Exists))
            {
                File.Delete(file);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return !files.Any(File.Exists);
    }

    /// <summary>The code in the file in its shown form; null when the file is missing or holds no valid code.</summary>
    /// <param name="codeFile">The setup code file</param>
    public static string? ReadCode(string codeFile)
    {
        try
        {
            var file = new FileInfo(codeFile);
            if (!file.Exists || file.Length > SetupCodeRules.MaxInputLength)
            {
                return null;
            }

            var code = SetupCodeGate.Normalize(File.ReadAllText(codeFile, Encoding.ASCII));
            return code is not null && code.All(SetupCodeRules.Alphabet.Contains) ? SetupCodeGate.Format(code) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}