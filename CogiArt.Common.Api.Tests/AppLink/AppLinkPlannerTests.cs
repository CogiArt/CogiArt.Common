// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The linked app's own address rule, whatever the source sends.</summary>
[TestFixture]
public class AppLinkPlannerTests
{
    private const string OwnKey = "sk-test-own";

    [TestCase("http://localhost:11434/v1/", null, false)]
    [TestCase("https://127.0.0.1/v1/", "sk-test-shared", true)]
    [TestCase("https://192.168.1.20/v1/", "sk-test-shared", true)]
    [TestCase("https://[fd00::1]/v1/", "sk-test-shared", true)]
    [TestCase("https://modelbox/v1/", "sk-test-shared", true)]
    [TestCase("http://models.example.com/v1/", "sk-test-shared", true)]
    [TestCase("https://modelbox.fritz.box/v1/", "sk-test-shared", true)]
    [TestCase("https://modelbox.home/v1/", "sk-test-shared", true)]
    [TestCase("https://modelbox.localdomain/v1/", "sk-test-shared", true)]
    public void A_refused_address_is_named_and_stored_nowhere(string address, string? key, bool requiresApiKey)
    {
        var protector = Protector();
        var own = Provider("own", protector.Protect(OwnKey), isShared: false);
        var shared = Provider("shared", protector.Protect("sk-test-old"), isShared: true);
        var content = new AppLinkAiContent
        {
            Providers =
            [
                FakeSharedProviders.Provider("own", key, address, requiresApiKey),
                FakeSharedProviders.Provider("shared", key, address, requiresApiKey),
                FakeSharedProviders.Provider("new", key, address, requiresApiKey),
            ],
        };

        var plan = Planner(protector).Plan(
            new AppLinkLocalSettings([own, shared], []), content, confirmedByOwner: true, sourceHasShared: true);

        plan.Notes.Providers.Count.ShouldBe(3);
        plan.Notes.Providers.ShouldAllBe(entry => entry.Kind == AppLinkEntryKind.AddressRefused);
        plan.NewProviders.ShouldBeEmpty();
        own.IsShared.ShouldBeFalse();
        own.IsEnabled.ShouldBeTrue();
        protector.Unprotect(own.ProtectedApiKey!).ShouldBe(OwnKey);
        shared.IsEnabled.ShouldBeFalse();
        shared.ProtectedApiKey.ShouldBeNull();
    }

    [TestCase("earlier", "http://models.example.com/v1/", "sk-test-shared")]
    [TestCase("other", "http://models.example.com/v1/", "sk-test-shared")]
    [TestCase("other", "https://192.168.1.20/v1/", "sk-test-shared")]
    [TestCase("other", "https://models.example.com/v1/", null)]
    public void A_provider_that_is_refused_here_does_not_count_as_shared_and_the_earlier_copies_stay(
        string id, string address, string? key)
    {
        var protector = Protector();
        var earlier = Provider("earlier", protector.Protect(OwnKey), isShared: true);
        var model = new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "earlier-model", ModelName = "Earlier model", ProviderId = "earlier", IsEnabled = true,
            IsDefault = true,
        };
        var local = new AppLinkLocalSettings([earlier], [model]);
        var refused = new AppLinkAiContent { Providers = [FakeSharedProviders.Provider(id, key, address)] };

        var first = Planner(protector).Plan(local, refused, confirmedByOwner: true);
        ShouldStay();
        first.Notes.Providers.ShouldContain(entry =>
            entry.ProviderId == id && (entry.Kind == AppLinkEntryKind.AddressRefused || entry.Kind == AppLinkEntryKind.NotAccepted));
        first.Notes.KeptUntilShared.ShouldBe(["earlier"]);

        // Nor does it count at the next check, when the source has withdrawn it again.
        Planner(protector).Plan(
            local, new AppLinkAiContent(), confirmedByOwner: false, sourceHasShared: first.Notes.SourceHasShared());
        ShouldStay();

        void ShouldStay()
        {
            earlier.IsEnabled.ShouldBeTrue();
            protector.Unprotect(earlier.ProtectedApiKey.ShouldNotBeNull()).ShouldBe(OwnKey);
            model.IsEnabled.ShouldBeTrue();
        }
    }

    [Test]
    public void What_was_taken_over_once_counts_also_after_the_source_only_offers_what_is_refused_here()
    {
        var protector = Protector();
        var taken = Provider("taken", protector.Protect(OwnKey), isShared: true);
        var local = new AppLinkLocalSettings([taken], []);
        var refused = new AppLinkAiContent { Providers = [FakeSharedProviders.Provider("taken", null)] };

        var plan = Planner(protector).Plan(local, refused, confirmedByOwner: false, sourceHasShared: true);
        plan.Notes.Providers.ShouldHaveSingleItem().Kind.ShouldBe(AppLinkEntryKind.NotAccepted);
        Planner(protector).Plan(local, new AppLinkAiContent(), confirmedByOwner: false, sourceHasShared: plan.Notes.SourceHasShared());

        taken.IsEnabled.ShouldBeFalse();
        taken.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public void Entries_that_could_not_be_created_here_are_not_taken_over()
    {
        var content = new AppLinkAiContent
        {
            Providers =
            [
                FakeSharedProviders.Provider("has space", "sk-test-a", "https://a.example.com/v1/"),
                FakeSharedProviders.Provider("has/slash", "sk-test-b", "https://b.example.com/v1/"),
                Entry("version", apiVersion: "v 1"),
                Entry("long-address", baseUrl: "https://c.example.com/" + new string('a', 600) + "/"),
                Entry("fine", priority: 0, models:
                [
                    FakeSharedProviders.Model("ok"), FakeSharedProviders.Model("with/slash"), FakeSharedProviders.Model(".."),
                ]),
            ],
        };

        var plan = Planner(Protector()).Plan(new AppLinkLocalSettings([], []), content, confirmedByOwner: true);

        var fine = plan.NewProviders.ShouldHaveSingleItem();
        fine.ProviderId.ShouldBe("fine");
        fine.ProviderName.Length.ShouldBeLessThanOrEqualTo(LlmProviderRules.NameMaxLength);
        fine.Priority.ShouldBe(LlmProviderRules.MinPriority);
        plan.NewModels.ShouldHaveSingleItem().ModelId.ShouldBe("ok");
        plan.Notes.SkippedModels.Count.ShouldBe(2);
        plan.Notes.Providers.Count(entry => entry.Kind == AppLinkEntryKind.NotAccepted).ShouldBe(4);
    }

    [Test]
    public void Replacing_the_own_local_provider_still_asks_before_its_default_model_is_replaced()
    {
        var (plan, _) = PlanOverOwnLocalDefault(declined: null);

        plan.NewDefault.ShouldBeNull();
        var question = plan.Notes.DefaultQuestion.ShouldNotBeNull();
        question.ModelId.ShouldBe("cloud-model");
        question.OwnName.ShouldBe("Local model");
    }

    [Test]
    public void A_declined_default_is_not_taken_once_the_own_default_model_is_switched_off()
    {
        var (plan, own) = PlanOverOwnLocalDefault(declined: null);
        own.IsEnabled.ShouldBeFalse();

        var next = Planner(Protector()).Plan(
            new AppLinkLocalSettings([.. plan.NewProviders], [own, .. plan.NewModels]), CloudContent(), confirmedByOwner: true,
            declinedDefault: "cloud-model");

        next.NewDefault.ShouldBeNull();
        next.Notes.DefaultQuestion.ShouldBeNull();
    }

    [Test]
    public void A_local_default_whose_provider_is_switched_off_is_still_not_replaced_without_asking()
    {
        var (provider, model) = OwnLocalDefault();
        provider.IsEnabled = false;
        var content = new AppLinkAiContent
        {
            Providers = [Entry("cloud", models: [FakeSharedProviders.Model("cloud-model")])],
            DefaultModelId = "cloud-model",
        };

        var plan = Planner(Protector()).Plan(new AppLinkLocalSettings([provider], [model]), content, confirmedByOwner: true);

        plan.NewDefault.ShouldBeNull();
        plan.Notes.DefaultQuestion.ShouldNotBeNull().OwnOff.ShouldBeTrue();
        plan.Notes.DefaultInCloud.ShouldBeTrue();
    }

    [Test]
    public void A_local_default_that_stays_usable_can_be_kept()
    {
        var (provider, model) = OwnLocalDefault();
        var content = new AppLinkAiContent
        {
            Providers = [Entry("cloud", models: [FakeSharedProviders.Model("cloud-model")])],
            DefaultModelId = "cloud-model",
        };

        var plan = Planner(Protector()).Plan(new AppLinkLocalSettings([provider], [model]), content, confirmedByOwner: true);

        plan.Notes.DefaultQuestion.ShouldNotBeNull().OwnOff.ShouldBeFalse();
    }

    [TestCase("https://own.example.com/v1/", true)]
    [TestCase("http://localhost:11434/v1/", false)]
    public void An_own_default_in_use_is_not_replaced_by_a_local_one_of_the_source_without_asking(string address, bool requiresApiKey)
    {
        var protector = Protector();
        var (provider, model) = OwnDefaultAt(address, requiresApiKey ? protector.Protect(OwnKey) : null, requiresApiKey);

        var plan = Planner(protector).Plan(
            new AppLinkLocalSettings([provider], [model]), LocalContent(), confirmedByOwner: false, sameMachine: true);

        plan.NewDefault.ShouldBeNull();
        plan.Notes.DefaultQuestion.ShouldNotBeNull().OwnOff.ShouldBeFalse();
        plan.Notes.DefaultInCloud.ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public void An_own_default_whose_provider_is_off_but_holds_a_key_is_not_replaced_without_asking(bool cloudOffered)
    {
        var protector = Protector();
        var (provider, model) = OwnDefaultAt("https://own.example.com/v1/", protector.Protect(OwnKey), requiresApiKey: true);
        provider.IsEnabled = false;
        var content = cloudOffered
            ? new AppLinkAiContent { Providers = [Entry("cloud", models: [FakeSharedProviders.Model("source-model")])], DefaultModelId = "source-model" }
            : LocalContent();

        var plan = Planner(protector).Plan(
            new AppLinkLocalSettings([provider], [model]), content, confirmedByOwner: false, sameMachine: true);

        plan.NewDefault.ShouldBeNull();
        var question = plan.Notes.DefaultQuestion.ShouldNotBeNull();
        (question.ModelId, question.OwnName, question.OwnOff).ShouldBe(("source-model", model.ModelName, true));
        plan.Notes.DefaultInCloud.ShouldBe(cloudOffered);
        provider.IsEnabled.ShouldBeFalse();
    }

    [TestCase(true, false, false)]
    [TestCase(false, false, false)]
    [TestCase(true, true, true)]
    [TestCase(false, true, true)]
    public void A_default_whose_cloud_provider_lacks_its_key_or_is_the_source_s_follows_at_once(bool isOn, bool hasKey, bool isShared)
    {
        var protector = Protector();
        var (provider, model) = OwnDefaultAt("https://own.example.com/v1/", hasKey ? protector.Protect(OwnKey) : null, requiresApiKey: true);
        provider.IsEnabled = isOn;
        provider.IsShared = isShared;

        var plan = Planner(protector).Plan(
            new AppLinkLocalSettings([provider], [model]), LocalContent(), confirmedByOwner: false, sameMachine: true);

        plan.Notes.DefaultQuestion.ShouldBeNull();
        plan.NewDefault.ShouldNotBeNull().ModelId.ShouldBe("source-model");
    }

    private static (LlmProviderSetting Provider, LlmModelSetting Model) OwnDefaultAt(string address, string? protectedKey, bool requiresApiKey)
    {
        var (provider, model) = OwnLocalDefault();
        provider.BaseUrl = address;
        provider.RequiresApiKey = requiresApiKey;
        provider.ProtectedApiKey = protectedKey;
        return (provider, model);
    }

    private static AppLinkAiContent LocalContent() => new()
    {
        Providers =
        [
            FakeSharedProviders.Provider(
                "source", null, "http://localhost:8080/v1/", requiresApiKey: false, models: FakeSharedProviders.Model("source-model")),
        ],
        DefaultModelId = "source-model",
    };

    [Test]
    public void The_question_is_asked_again_while_the_replaced_default_is_still_unanswered()
    {
        var (plan, own) = PlanOverOwnLocalDefault(declined: null);

        var next = Planner(Protector()).Plan(
            new AppLinkLocalSettings([], [own, .. plan.NewModels]), new AppLinkAiContent { Providers = [], DefaultModelId = null },
            confirmedByOwner: true, ownDefaultBefore: plan.Notes.OwnDefault);

        next.Notes.OwnDefault.ShouldBe("Local model");
    }

    [Test]
    public void A_default_the_owner_chose_since_then_is_no_longer_the_replaced_one()
    {
        var chosen = new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "other", ModelName = "Other model", ProviderId = "own", IsEnabled = true, IsDefault = true,
        };

        var plan = Planner(Protector()).Plan(
            new AppLinkLocalSettings([], [chosen]), CloudContent(), confirmedByOwner: true, ownDefaultBefore: "Local model");

        plan.Notes.OwnDefault.ShouldBeNull();
    }

    private static (LlmProviderSetting Provider, LlmModelSetting Model) OwnLocalDefault()
    {
        var provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = "own", ProviderName = "own", BaseUrl = "http://localhost:11434/v1/",
            RequiresApiKey = false, IsEnabled = true,
        };
        var model = new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "local-model", ModelName = "Local model", ProviderId = "own", IsEnabled = true,
            IsDefault = true,
        };
        return (provider, model);
    }

    private static (AppLinkPlan Plan, LlmModelSetting Own) PlanOverOwnLocalDefault(string? declined)
    {
        var (provider, model) = OwnLocalDefault();
        var plan = Planner(Protector()).Plan(
            new AppLinkLocalSettings([provider], [model]), CloudContent(), confirmedByOwner: true, declinedDefault: declined);
        return (plan, model);
    }

    private static AppLinkAiContent CloudContent() => new()
    {
        Providers = [Entry("own", models: [FakeSharedProviders.Model("cloud-model")])],
        DefaultModelId = "cloud-model",
    };

    private static SharedAiProvider Entry(
        string id, string? apiVersion = "v1", string? baseUrl = null, int priority = 1, SharedAiModel[]? models = null) => new()
    {
        ProviderId = id,
        ProviderName = new string('n', 150),
        ApiKey = "sk-test-shared",
        BaseUrl = baseUrl ?? "https://fine.example.com/v1/",
        ApiVersion = apiVersion,
        RequiresApiKey = true,
        IsEnabled = true,
        Priority = priority,
        Models = models ?? [],
    };

    private static DataProtectionSecretProtector Protector() =>
        new(new EphemeralDataProtectionProvider(), Options.Create(Common()));

    private static CogiArt.Common.Api.Core.CogiArtCommonOptions Common() =>
        new() { Llm = { SecretPurpose = "tests.llm.v1" } };

    private static AppLinkPlanner Planner(ISecretProtector protector) =>
        new(protector, new LlmEndpointPolicy(Options.Create(Common())), new ManualTimeProvider(DateTimeOffset.UnixEpoch));

    private static LlmProviderSetting Provider(string id, string protectedKey, bool isShared) => new()
    {
        Id = Guid.NewGuid(), ProviderId = id, ProviderName = id, BaseUrl = "https://own.example.com/v1/", RequiresApiKey = true,
        IsEnabled = true, IsShared = isShared, ProtectedApiKey = protectedKey,
    };
}
