// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The stored model per task: one row per task key, an upsert replaces the choice, removing a task's row leaves the others.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmTaskModelRepositoryTests
{
    private static readonly DateTime First = new(2026, 12, 17, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Second = new(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);

    private TestDbContext _context = null!;
    private LlmTaskModelRepository<TestDbContext> _repository = null!;
    private Guid _modelA;
    private Guid _modelB;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _repository = new LlmTaskModelRepository<TestDbContext>(_context);
        _context.Set<LlmProviderSetting>().Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = "p", ProviderName = "P", BaseUrl = "https://llm.test/v1/", IsEnabled = true, Priority = 1,
        });
        await _context.SaveChangesAsync();
        var a = new LlmModelSetting { Id = Guid.NewGuid(), ModelId = "a", ModelName = "A", ApiModelId = "a", ProviderId = "p", IsEnabled = true };
        var b = new LlmModelSetting { Id = Guid.NewGuid(), ModelId = "b", ModelName = "B", ApiModelId = "b", ProviderId = "p", IsEnabled = true };
        _context.Set<LlmModelSetting>().AddRange(a, b);
        await _context.SaveChangesAsync();
        (_modelA, _modelB) = (a.Id, b.Id);
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task An_upsert_replaces_the_choice_of_the_same_task()
    {
        await _repository.UpsertAsync("writing", _modelA, First, CancellationToken.None);
        await _repository.UpsertAsync("writing", _modelB, Second, CancellationToken.None);

        var row = (await _repository.ListAsync(CancellationToken.None)).ShouldHaveSingleItem();
        (row.TaskKey, row.ModelSettingId, row.UpdatedUtc).ShouldBe(("writing", _modelB, Second));
        (await _repository.FindModelOfTaskAsync("writing", CancellationToken.None))!.ModelId.ShouldBe("b");
    }

    [Test]
    public async Task Removing_a_task_leaves_the_others()
    {
        await _repository.UpsertAsync("writing", _modelA, First, CancellationToken.None);
        await _repository.UpsertAsync("speech-correction", _modelB, First, CancellationToken.None);

        await _repository.RemoveAsync("writing", CancellationToken.None);

        (await _repository.ListAsync(CancellationToken.None)).ShouldHaveSingleItem().TaskKey.ShouldBe("speech-correction");
        (await _repository.FindModelOfTaskAsync("writing", CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_row_for_a_missing_model_is_refused_by_the_database()
    {
        (await _repository.UpsertAsync("writing", Guid.NewGuid(), First, CancellationToken.None)).ShouldBeFalse();

        (await _repository.ListAsync(CancellationToken.None)).ShouldBeEmpty();
    }
}