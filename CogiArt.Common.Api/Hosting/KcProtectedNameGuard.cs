// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// For a guard test of an app: <see cref="KcProtectedDataCheck"/> finds protected data by the word "protected" in the column name, so
/// every result of a <c>Protect</c> call has to be written straight into a member with "Protected" in its name. A source scan that
/// fails on doubt: a call it cannot follow (a method argument, a return value, a local variable, a method group) is a finding unless
/// the app lists it with a reason. Between the target and the call it accepts a conditional, parentheses and
/// <c>Convert.ToBase64String</c>. It does not see a column name mapped by hand, or a method of another name that protects.
/// </summary>
public static partial class KcProtectedNameGuard
{
    private const string NamePart = "Protected";
    private const string Encoder = "Convert.ToBase64String";
    private const string ComparisonStarts = "=!<>";
    private const string InterpolationMark = "$";
    private const char Blank = ' ';
    private const char LineBreak = '\n';

    /// <param name="sources">The text of each source file of the app project by its path</param>
    /// <param name="exceptions">The calls the app accepts, each with its reason</param>
    /// <returns>One sentence per finding, and per exception without a reason or that does not fit exactly one call</returns>
    public static IReadOnlyList<string> Problems(
        IReadOnlyDictionary<string, string> sources, IReadOnlyCollection<KcProtectedNameException> exceptions)
    {
        var findings = sources.SelectMany(source => Findings(source.Key.Replace('\\', '/'), source.Value)).ToList();
        var problems = new List<string>();
        foreach (var exception in exceptions)
        {
            if (string.IsNullOrWhiteSpace(exception.Reason))
            {
                problems.Add($"The exception for {exception.File} has no reason.");
            }

            var covered = findings.Count(finding => Covers(exception, finding));
            if (covered != 1)
            {
                problems.Add($"The exception for {exception.File} ({exception.SourceText}) fits {covered} calls instead of one.");
            }
        }

        problems.AddRange(findings.Where(finding => !exceptions.Any(exception => Covers(exception, finding)))
            .Select(finding => $"{finding.File}:{finding.Line} protects a value whose target is not named {NamePart}: {finding.Code}"));
        return problems;
    }

    private static bool Covers(KcProtectedNameException exception, (string File, int Line, string Code) finding) =>
        !string.IsNullOrWhiteSpace(exception.File) && !string.IsNullOrWhiteSpace(exception.SourceText)
        && ("/" + finding.File).EndsWith("/" + exception.File, StringComparison.Ordinal)
        && finding.Code.Contains(exception.SourceText, StringComparison.Ordinal);

    private static IEnumerable<(string File, int Line, string Code)> Findings(string file, string source)
    {
        var code = NonCode().Replace(source, Blanked);
        var lines = source.Split(LineBreak);
        foreach (Match call in ProtectWord().Matches(code))
        {
            var before = code[..call.Index];
            if (!IsDeclaration(before) && !GoesToProtectedMember(before))
            {
                var line = before.Count(character => character == LineBreak);
                yield return (file, line + 1, lines[line].Trim());
            }
        }
    }

    /// <summary>Blanks a comment, character or string; an interpolated string stays, because it can hold a call.</summary>
    private static string Blanked(Match token) =>
        token.Value.StartsWith(InterpolationMark, StringComparison.Ordinal) || token.Value.StartsWith("@$", StringComparison.Ordinal)
            ? token.Value
            : new string(token.Value.Select(character => character == LineBreak ? LineBreak : Blank).ToArray());

    private static bool IsDeclaration(string before) => ReturnType().Match(before) is { Success: true } type && !Keyword().IsMatch(type.Value);

    /// <summary>
    /// Walks from the call back to the assignment it belongs to, over balanced parentheses and brackets. Anything that ends an
    /// expression before an assignment is found (a comma, a brace, a lambda arrow, the parenthesis of a method call) is a no.
    /// </summary>
    private static bool GoesToProtectedMember(string before)
    {
        var depth = 0;
        for (var index = before.Length - 1; index > 0; index--)
        {
            var character = before[index];
            if (character is ')' or ']')
            {
                depth++;
            }
            else if (character is '(' or '[' && depth > 0)
            {
                depth--;
            }
            else if (depth > 0)
            {
                continue;
            }
            else if (character is ',' or ';' or '{' or '}' or '[' || (character == '>' && before[index - 1] == '='))
            {
                return false;
            }
            else if (character == '(' && !OpensGroupOrEncoder(before[..index]))
            {
                return false;
            }
            else if (character == '=')
            {
                if (!ComparisonStarts.Contains(before[index - 1]) && !before.AsSpan(index + 1).StartsWith("="))
                {
                    return IsProtectedMember(before[..index]);
                }
            }
        }

        return false;
    }

    private static bool OpensGroupOrEncoder(string before)
    {
        var text = before.TrimEnd();
        return text.EndsWith(Encoder, StringComparison.Ordinal) || (text.Length > 0 && "=?:(".Contains(text[^1]));
    }

    private static bool IsProtectedMember(string before) =>
        Target().Match(before) is { Success: true } target
        && char.IsUpper(target.Groups["name"].Value[0])
        && target.Groups["name"].Value.Contains(NamePart, StringComparison.Ordinal);

    [GeneratedRegex(@"\bProtect\b")]
    private static partial Regex ProtectWord();

    [GeneratedRegex(@"(?<![\w.])[\w.]+(?:<[^;=(){}]*>)?(?:\[\])?\??\s+$", RegexOptions.RightToLeft)]
    private static partial Regex ReturnType();

    [GeneratedRegex(@"^(?:return|await|throw|new|in|is|as|and|or|not|else|do|case|when|yield|checked|unchecked)\b")]
    private static partial Regex Keyword();

    /// <summary>A member written to: at the start of a statement or of an initializer's entry, never after a type or another "=".</summary>
    [GeneratedRegex(@"(?:^|[;{},)(]|=>)\s*(?:\w+\s*[!?]?\s*\.\s*)*(?<name>\w+)\s*(?:\?\?)?$")]
    private static partial Regex Target();

    [GeneratedRegex("""
        (?<raw>\$*(?<quotes>"{3,})[\s\S]*?\k<quotes>)
        |(?<verbatim>(?:@\$|\$@|@)"(?:[^"]|"")*")
        |(?<string>\$?"(?:[^"\\\n]|\\.)*")
        |(?<char>'(?:[^'\\\n]|\\.)+')
        |(?<line>//[^\n]*)
        |(?<block>/\*[\s\S]*?\*/)
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex NonCode();
}
