// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// A resolved model comes from one place, the provider factory, which decides there whether its texts are masked. The unwrapped client
/// of a provider is built only for the model list, the model test and the cloud speech client, none of which sends a text of the app.
/// </summary>
[TestFixture]
public class ModelCallPathGuardTests
{
    private const string Factory = "LlmProviderFactory.cs";

    [TestCase(@"new ConfiguredLlm\(", new[] { Factory })]
    [TestCase(@"new MaskingLlmProvider\(", new[] { Factory })]
    [TestCase(@"\.CreateProviderAsync\(", new[] { "ModelEndpointLlmProviderClient.cs", "StoredKeyCloudSpeechProviderClient.cs" })]
    public void Only_the_named_files_use_it(string pattern, string[] files) =>
        RepositoryPaths.LibrarySourceFiles()
            .Where(path => Regex.IsMatch(File.ReadAllText(path), pattern))
            .Select(Path.GetFileName)
            .Order(StringComparer.Ordinal)
            .ShouldBe(files);

    [TestCase("ModelEndpointLlmProviderClient.cs", new[] { ".ProcessAsync(TestRequest(" })]
    [TestCase("StoredKeyCloudSpeechProviderClient.cs", new string[0])]
    public void An_unwrapped_client_is_asked_at_most_with_the_fixed_test_prompt(string file, string[] calls) =>
        Regex.Matches(
                File.ReadAllText(RepositoryPaths.LibrarySourceFiles().Single(path => Path.GetFileName(path) == file)),
                @"\.Process(?:Stream)?Async\((?:\w+\()?")
            .Select(match => match.Value)
            .ShouldBe(calls);
}
