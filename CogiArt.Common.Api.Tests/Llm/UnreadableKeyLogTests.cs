// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// A stored key that no longer opens is reported once per provider and stored value for the life of the process, not on every list
/// call (the provider list, the task list and the status polls ask many times a minute): the same key again writes nothing, another
/// provider and a newly stored key that fails as well are reported again.
/// </summary>
[TestFixture]
public class UnreadableKeyLogTests
{
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp() => _logs = new LogCapture();

    [Test]
    public void The_same_unreadable_key_is_reported_once()
    {
        var usability = LlmFactoryBuilder.Usability(LlmFactoryBuilder.Protector(), new CapturingLogger<LlmModelUsability>(_logs));
        var provider = Provider("groq", "not-a-protected-payload");

        usability.IsKeyUnreadable(provider).ShouldBeTrue();
        usability.IsKeyUnreadable(provider).ShouldBeTrue();
        usability.TryOpenKey(provider, out _).ShouldBeFalse();

        _logs.ErrorCount.ShouldBe(1);
    }

    [Test]
    public void Every_request_scope_shares_the_memory_of_the_process()
    {
        var reported = new UnreadableKeyLog();
        var provider = Provider("groq", "not-a-protected-payload");

        Usability(reported).IsKeyUnreadable(provider).ShouldBeTrue();
        Usability(reported).IsKeyUnreadable(provider).ShouldBeTrue();

        _logs.ErrorCount.ShouldBe(1);
    }

    [Test]
    public void Another_provider_and_a_newly_stored_key_that_fails_as_well_are_reported_again()
    {
        var usability = Usability(new UnreadableKeyLog());

        usability.IsKeyUnreadable(Provider("groq", "payload-a")).ShouldBeTrue();
        usability.IsKeyUnreadable(Provider("openai", "payload-a")).ShouldBeTrue();
        usability.IsKeyUnreadable(Provider("groq", "payload-b")).ShouldBeTrue();
        usability.IsKeyUnreadable(Provider("groq", "payload-b")).ShouldBeTrue();

        _logs.ErrorCount.ShouldBe(3);
        _logs.Messages.ShouldAllBe(message => !message.Contains("payload"));
    }

    [Test]
    public void The_library_keeps_one_memory_for_the_whole_application()
    {
        var services = new ServiceCollection()
            .AddCogiArtCommon<TestDbContext>(options => { options.Llm.Enabled = true; options.Llm.SecretPurpose = "p"; });

        services.Single(descriptor => descriptor.ServiceType == typeof(UnreadableKeyLog)).Lifetime
            .ShouldBe(ServiceLifetime.Singleton);
    }

    private LlmModelUsability Usability(UnreadableKeyLog reported) =>
        LlmFactoryBuilder.Usability(LlmFactoryBuilder.Protector(), new CapturingLogger<LlmModelUsability>(_logs), reported);

    private static LlmProviderSetting Provider(string providerId, string protectedKey) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = $"https://{providerId}.example/v1/",
        ProtectedApiKey = protectedKey, RequiresApiKey = true, IsEnabled = true, Priority = 1,
    };
}
