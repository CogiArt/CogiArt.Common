// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// No test host started by this project reaches a real speech service: a host that starts the speech area without its own address
/// would run the background model installation against <see cref="KcSpeechOptions.DefaultLocalSttUrl"/>, where a developer's
/// machine may have the real service running. A test source file that registers the library and starts a host must therefore switch the
/// speech area off or set <c>Speech.LocalSttUrl</c> (the shared closed port <see cref="TestHost.TestSpeechServiceUrl"/> or a fake address).
/// </summary>
[TestFixture]
public class SpeechTestHostIsolationGuardTests
{
    private const string RegistrationCall = "AddCogiArtCommon<";
    private const string HostStart = "StartAsync(";
    private const string ThisFile = nameof(SpeechTestHostIsolationGuardTests);
    private static readonly string[] Isolations = ["Speech.Enabled = false", "Speech.LocalSttUrl ="];

    [Test]
    public void A_test_file_that_starts_a_host_with_the_library_switches_speech_off_or_sets_its_address()
    {
        var offenders = RepositoryPaths.AllSourceFiles()
            .Where(path => path.Contains($"{Path.DirectorySeparatorChar}CogiArt.Common.Api.Tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !Path.GetFileNameWithoutExtension(path).Equals(ThisFile, StringComparison.Ordinal))
            .Where(path =>
            {
                var source = File.ReadAllText(path);
                return source.Contains(RegistrationCall, StringComparison.Ordinal)
                    && source.Contains(HostStart, StringComparison.Ordinal)
                    && !Isolations.Any(isolation => source.Contains(isolation, StringComparison.Ordinal));
            })
            .Select(RepositoryPaths.Relative)
            .ToList();

        offenders.ShouldBeEmpty();
    }

    [Test]
    public void The_shared_test_address_is_not_the_default_and_is_a_closed_loopback_port()
    {
        TestHost.TestSpeechServiceUrl.ShouldNotBe(KcSpeechOptions.DefaultLocalSttUrl);
        new Uri(TestHost.TestSpeechServiceUrl).IsLoopback.ShouldBeTrue();
        new Uri(TestHost.TestSpeechServiceUrl).Port.ShouldBe(9);
    }

    [Test]
    public async Task The_server_mode_host_with_speech_uses_the_closed_address()
    {
        await using var host = await ServerModeHost.StartAsync(speech: true);

        host.App.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.LocalSttUrl.ShouldBe(TestHost.TestSpeechServiceUrl);
    }

    [Test]
    public async Task The_hosting_check_host_with_speech_uses_the_closed_address()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(_ => { }, speech: true);

        app.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.LocalSttUrl.ShouldBe(TestHost.TestSpeechServiceUrl);
    }
}
