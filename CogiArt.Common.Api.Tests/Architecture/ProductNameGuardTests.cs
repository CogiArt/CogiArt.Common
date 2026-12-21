// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

[TestFixture]
public class ProductNameGuardTests
{
    private const string ProductNamePattern = @"\b(Auditus|Dictor|Ratio|Ianus|Dodi|Klacksy)\b";
    private const string StampPath = "rename/rename-stamp.json";
    private const string RetiredProperty = "retired";

    private static readonly Regex ProductNames = new(ProductNamePattern, RegexOptions.CultureInvariant);

    [Test]
    public void Library_never_names_an_including_app()
    {
        var offenders = RepositoryPaths.LibrarySourceFiles()
            .Where(path => ProductNames.IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void Library_and_tests_never_use_a_retired_name()
    {
        var retired = RetiredNames();
        retired.ShouldNotBeEmpty();
        var pattern = new Regex(@"\b(" + string.Join("|", retired.Select(Regex.Escape)) + @")\b", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        var offenders = RepositoryPaths.AllSourceFiles()
            .Where(path => pattern.IsMatch(File.ReadAllText(path)))
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static List<string> RetiredNames()
    {
        using var stamp = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.RepositoryRoot(), StampPath)));
        return stamp.RootElement.GetProperty(RetiredProperty).EnumerateArray().Select(item => item.GetString()!).ToList();
    }
}