// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

[TestFixture]
[NonParallelizable]
public class LlmProviderRepositoryTests
{
    private const string ProviderId = "groq";

    private TestDbContext _context = null!;
    private LlmSettingsRepository<TestDbContext> _repository = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _repository = new LlmSettingsRepository<TestDbContext>(_context);
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task A_new_provider_is_stored_with_its_priority()
    {
        (await _repository.TryAddProviderAsync(NewProvider(ProviderId), CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.Set<LlmProviderSetting>().SingleAsync();
        (stored.ProviderId, stored.Priority).ShouldBe((ProviderId, 7));
    }

    [TestCase(ProviderId)]
    [TestCase("GROQ")]
    public async Task A_provider_whose_id_exists_in_any_letter_case_is_refused_and_nothing_is_stored(string secondId)
    {
        await _repository.TryAddProviderAsync(NewProvider(ProviderId), CancellationToken.None);

        (await _repository.TryAddProviderAsync(NewProvider(secondId), CancellationToken.None)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmProviderSetting>().CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Parallel_adds_of_the_same_id_store_exactly_one_provider()
    {
        var adds = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var context = TestDatabase.CreateContext();
            return await new LlmSettingsRepository<TestDbContext>(context).TryAddProviderAsync(NewProvider(ProviderId), CancellationToken.None);
        });

        var results = await Task.WhenAll(adds);

        results.Count(added => added).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.Set<LlmProviderSetting>().CountAsync()).ShouldBe(1);
    }

    private static LlmProviderSetting NewProvider(string providerId) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = "Groq", BaseUrl = "https://api.groq.com/openai/v1/",
        RequiresApiKey = true, IsEnabled = true, Priority = 7,
    };
}
