// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
[NonParallelizable]
public class LlmSharedAiProviderReaderTests
{
    private const string Key = "sk-test-1";

    private TestDbContext _context = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = Protector("tests.reader.v1");
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task It_hands_over_every_provider_and_only_the_usable_ones_travel()
    {
        await AddAsync("cloud", enabled: true, _protector.Protect(Key));
        await AddAsync("off", enabled: false, _protector.Protect(Key));
        _context.Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ProviderId = "cloud", ModelId = "m", ModelName = "Model", ApiModelId = "api-m",
            IsEnabled = true, IsDefault = true,
        });
        await _context.SaveChangesAsync();

        var set = await Reader().ReadAsync(CancellationToken.None);

        set.Providers.Select(provider => (provider.ProviderId, provider.IsEnabled, provider.ApiKey))
            .ShouldBe([("cloud", true, Key), ("off", false, Key)], ignoreOrder: true);
        set.Providers.Single(provider => provider.ProviderId == "cloud").Models.Single().ApiModelId.ShouldBe("api-m");
        set.DefaultModelId.ShouldBe("m");
        AppLinkTravelRule.Select(set, allowKeyOverPlainHttp: false).Providers.Select(provider => provider.ProviderId)
            .ShouldBe(["cloud"]);
    }

    [Test]
    public async Task A_key_that_cannot_be_opened_throws()
    {
        await AddAsync("cloud", enabled: true, Protector("tests.other.v1").Protect(Key));

        await Should.ThrowAsync<CryptographicException>(() => Reader().ReadAsync(CancellationToken.None));
    }

    private static DataProtectionSecretProtector Protector(string purpose) =>
        new(new EphemeralDataProtectionProvider(), Options(purpose));

    private static IOptions<CogiArtCommonOptions> Options(string purpose)
    {
        var options = new CogiArtCommonOptions();
        options.Llm.SecretPurpose = purpose;
        return Microsoft.Extensions.Options.Options.Create(options);
    }

    private LlmSharedAiProviderReader Reader() =>
        new(new LlmSettingsRepository<TestDbContext>(_context), _protector, Options("tests.reader.v1"));

    private async Task AddAsync(string providerId, bool enabled, string protectedKey)
    {
        _context.Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, ProtectedApiKey = protectedKey,
            BaseUrl = "https://ai.example.com/v1/", RequiresApiKey = true, IsEnabled = enabled, Priority = 1,
        });
        await _context.SaveChangesAsync();
    }
}
