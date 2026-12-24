// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Encodings.Web;
using System.Text.Json;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Tools;

/// <summary>
/// What another app changed in an accepted tool, as lines for a person: name and fingerprint, the accepted title and text after "- ",
/// the present ones after "+ ", and the lines of the input schema that differ. The text is the other app's: every line of it carries its
/// sign, so it cannot pass for a line of the command, and control and format characters are gone. What was removed and what cannot be
/// compared is said.
/// </summary>
public static class McpClientToolChangeText
{
    private const string Old = "- ";
    private const string New = "+ ";
    private const long MaxComparedCells = 4_000_000;
    private static readonly string[] LineBreaks = ["\r\n", "\n", "\r", "\u2028", "\u2029", "\u0085"];
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="tool">A tool that was accepted before</param>
    public static IReadOnlyList<string> Of(McpClientToolSummary tool)
    {
        List<string> lines = ["tool " + tool.Name, "fingerprint " + tool.SeenFingerprint];
        var before = lines.Count;
        AddWhole(lines, "title", tool.Accepted?.Title, tool.Title);
        AddWhole(lines, "description", tool.Accepted?.Description, tool.Description);
        var schema = Differences(Schema(tool.Accepted?.InputSchema ?? default), Schema(tool.InputSchema));
        if (schema.Count > 0)
        {
            lines.Add("input schema:");
            lines.AddRange(schema);
        }

        if (lines.Count == before)
        {
            lines.Add("no visible difference");
        }

        if (tool.HadHiddenCharacters || HidesCharacters(tool.InputSchema))
        {
            lines.Add("hidden characters were removed from the present text above; the other app sends them");
        }

        lines.Add("not compared: the output schema and the hints as they were accepted are not kept; they may have changed too");
        if (tool.Policy == McpClientToolPolicy.Off)
        {
            lines.Add("switched off by the owner: accepting the change leaves it off");
        }

        lines.Add($"hints now: reads only {Word(tool.Hints.ReadOnly)}, destroys {Word(tool.Hints.Destructive)}, reaches outside {Word(tool.Hints.OpenWorld)}");
        return lines;
    }

    private static string Word(bool? hint) => hint switch { true => "yes", false => "no", _ => "not said" };

    private static void AddWhole(List<string> lines, string what, string? accepted, string? present)
    {
        var (old, now) = (Lines(accepted), Lines(present));
        if (old.SequenceEqual(now, StringComparer.Ordinal))
        {
            return;
        }

        lines.Add(what + ":");
        lines.AddRange(old.Select(line => Old + line));
        lines.AddRange(now.Select(line => New + line));
    }

    private static string[] Schema(JsonElement schema) =>
        schema.ValueKind == JsonValueKind.Undefined ? [] : Lines(JsonSerializer.Serialize(schema, Indented));

    private static bool HidesCharacters(JsonElement schema) =>
        schema.ValueKind switch
        {
            JsonValueKind.Object => schema.EnumerateObject().Any(property => Hides(property.Name) || HidesCharacters(property.Value)),
            JsonValueKind.Array => schema.EnumerateArray().Any(HidesCharacters),
            JsonValueKind.String => Hides(schema.GetString()),
            _ => false,
        };

    private static bool Hides(string? text) =>
        !string.Equals(text ?? string.Empty, TextSanitizer.RemoveFormatCharacters(text), StringComparison.Ordinal);

    private static string[] Lines(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : text.Split(LineBreaks, StringSplitOptions.None)
                .Select(line => TextSanitizer.Clean(TextSanitizer.RemoveFormatCharacters(line), line.Length, allowLineBreaks: false))
                .ToArray();

    /// <summary>The lines only one side has, in order (longest common subsequence); both sides whole when they are too long to compare.</summary>
    private static List<string> Differences(string[] old, string[] now)
    {
        if (old.SequenceEqual(now, StringComparer.Ordinal))
        {
            return [];
        }

        if ((long)old.Length * now.Length > MaxComparedCells)
        {
            return [.. old.Select(line => Old + line), .. now.Select(line => New + line)];
        }

        var common = new int[old.Length + 1, now.Length + 1];
        for (var i = old.Length - 1; i >= 0; i--)
        {
            for (var j = now.Length - 1; j >= 0; j--)
            {
                common[i, j] = old[i] == now[j] ? common[i + 1, j + 1] + 1 : Math.Max(common[i + 1, j], common[i, j + 1]);
            }
        }

        var lines = new List<string>();
        var (a, b) = (0, 0);
        while (a < old.Length || b < now.Length)
        {
            if (a < old.Length && b < now.Length && old[a] == now[b])
            {
                (a, b) = (a + 1, b + 1);
            }
            else if (b == now.Length || (a < old.Length && common[a + 1, b] >= common[a, b + 1]))
            {
                lines.Add(Old + old[a++]);
            }
            else
            {
                lines.Add(New + now[b++]);
            }
        }

        return lines;
    }
}
