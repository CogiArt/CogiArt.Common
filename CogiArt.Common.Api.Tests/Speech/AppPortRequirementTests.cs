// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// An app that keeps its own correction model resolver or cloud speech source can make the start fail-closed: with
/// <see cref="KcSpeechOptions.RequireAppCorrectionResolver"/> or <see cref="KcSpeechOptions.RequireAppCloudSpeechProviderSource"/> the
/// start fails while the library's default (with or without the LLM bridges) is the active registration, whether the app registered
/// nothing or registered in an order that lets the default win. The app's own registration, before or after <c>AddCogiArtCommon</c>,
/// passes; without the speech area the flags have no effect.
/// </summary>
[TestFixture]
public class AppPortRequirementTests
{
    private const string TestSecretPurpose = "CogiArt.Common.Tests.Secrets.v1";

    [Test]
    public void Both_requirements_are_off_by_default_and_the_library_defaults_start()
    {
        var speech = new KcSpeechOptions();
        speech.RequireAppCorrectionResolver.ShouldBeFalse();
        speech.RequireAppCloudSpeechProviderSource.ShouldBeFalse();

        Start(llm: false, configure: _ => { }).Speech.Enabled.ShouldBeTrue();
        Start(llm: true, configure: _ => { }).Llm.Enabled.ShouldBeTrue();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void A_required_correction_resolver_stops_the_start_while_the_library_default_is_active(bool llm) =>
        StartFails(llm, speech => speech.RequireAppCorrectionResolver = true).ShouldContain(KcSpeechOptions.MissingAppCorrectionResolverMessage);

    [TestCase(false)]
    [TestCase(true)]
    public void A_required_cloud_source_stops_the_start_while_the_library_default_is_active(bool llm) =>
        StartFails(llm, speech => speech.RequireAppCloudSpeechProviderSource = true)
            .ShouldContain(KcSpeechOptions.MissingAppCloudSpeechProviderSourceMessage);

    [TestCase(false)]
    [TestCase(true)]
    public void The_app_ports_registered_before_AddCogiArtCommon_pass(bool llm) =>
        Start(llm, RequireBoth, before: AddAppPorts).Speech.RequireAppCorrectionResolver.ShouldBeTrue();

    [Test]
    public void The_app_ports_registered_after_AddCogiArtCommon_win_and_pass() =>
        Start(llm: true, RequireBoth, after: AddAppPorts).Speech.RequireAppCloudSpeechProviderSource.ShouldBeTrue();

    [Test]
    public void An_app_port_given_as_a_factory_counts_as_the_app_s()
    {
        Start(
                llm: true,
                RequireBoth,
                before: services =>
                {
                    services.AddScoped<ISpeechCorrectionModelResolver>(_ => new AppSpeechCorrectionModelResolver());
                    services.AddScoped<ICloudSpeechProviderSource>(_ => new FakeCloudSpeechProviderSource());
                })
            .Speech.RequireAppCorrectionResolver.ShouldBeTrue();
    }

    [Test]
    public void Only_one_of_the_two_ports_from_the_app_still_stops_the_start_for_the_other()
    {
        StartFails(llm: true, RequireBoth, before: services => services.AddScoped<ISpeechCorrectionModelResolver, AppSpeechCorrectionModelResolver>())
            .ShouldContain(KcSpeechOptions.MissingAppCloudSpeechProviderSourceMessage);
    }

    [Test]
    public void Without_the_speech_area_the_requirements_have_no_effect()
    {
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
            {
                options.Speech.Enabled = false;
                RequireBoth(options.Speech);
            })
            .BuildServiceProvider();

        provider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.Enabled.ShouldBeFalse();
    }

    private static void RequireBoth(KcSpeechOptions speech)
    {
        speech.RequireAppCorrectionResolver = true;
        speech.RequireAppCloudSpeechProviderSource = true;
    }

    private static void AddAppPorts(IServiceCollection services)
    {
        services.AddScoped<ISpeechCorrectionModelResolver, AppSpeechCorrectionModelResolver>();
        services.AddScoped<ICloudSpeechProviderSource, FakeCloudSpeechProviderSource>(_ => new FakeCloudSpeechProviderSource());
    }

    private static string StartFails(
        bool llm, Action<KcSpeechOptions> configure, Action<IServiceCollection>? before = null, Action<IServiceCollection>? after = null) =>
        Should.Throw<OptionsValidationException>(() => Start(llm, configure, before, after)).Message;

    private static CogiArtCommonOptions Start(
        bool llm, Action<KcSpeechOptions> configure, Action<IServiceCollection>? before = null, Action<IServiceCollection>? after = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        before?.Invoke(services);
        services.AddCogiArtCommon<TestDbContext>(options =>
        {
            options.Llm.Enabled = llm;
            options.Llm.SecretPurpose = TestSecretPurpose;
            configure(options.Speech);
        });
        after?.Invoke(services);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
    }
}
