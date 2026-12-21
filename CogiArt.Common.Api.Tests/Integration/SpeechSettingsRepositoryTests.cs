// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The single speech settings row: nothing before the first save, one row after any number of saves (the second replaces every
/// value), two racing first saves leave
/// one row, and the database refuses a second row.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechSettingsRepositoryTests
{
    private const string CheckViolation = "23514";
    private const string DefaultVoice = "supertonic:F1";
    private const string OtherVoice = "supertonic:M3";
    private const int SecondRowId = 2;
    private const int RaceRounds = 25;

    private static readonly DateTime First = new(2026, 11, 29, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Second = new(2026, 11, 29, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Nothing_is_stored_before_the_first_save()
    {
        await using var context = TestDatabase.CreateContext();

        (await new SpeechSettingsRepository<TestDbContext>(context).FindAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task The_saved_row_is_found_with_every_value()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, true, DefaultVoice, null, null, null, First, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await new SpeechSettingsRepository<TestDbContext>(check).FindAsync(CancellationToken.None);

        found.ShouldNotBeNull();
        found.Id.ShouldBe(SpeechFieldLimits.SingleRowId);
        found.Engine.ShouldBe(SpeechEngine.LocalStt);
        found.SpokenReplies.ShouldBe(true);
        found.ReplyVoice.ShouldBe(DefaultVoice);
        found.UpdatedUtc.ShouldBe(First);
    }

    [Test]
    public async Task Spoken_replies_and_voice_round_trip()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, false, OtherVoice, null, null, null, First, CancellationToken.None);
        }

        await using (var check = TestDatabase.CreateContext())
        {
            var found = await new SpeechSettingsRepository<TestDbContext>(check).FindAsync(CancellationToken.None);
            found.ShouldNotBeNull();
            found.SpokenReplies.ShouldBe(false);
            found.ReplyVoice.ShouldBe(OtherVoice);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, true, DefaultVoice, null, null, null, Second, CancellationToken.None);
        }

        await using var again = TestDatabase.CreateContext();
        var second = await new SpeechSettingsRepository<TestDbContext>(again).FindAsync(CancellationToken.None);
        second!.SpokenReplies.ShouldBe(true);
        second.ReplyVoice.ShouldBe(DefaultVoice);
    }

    [Test]
    public async Task The_database_refuses_a_voice_outside_the_list()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO speech_setting (id, engine, updated_utc, reply_voice) VALUES ({SpeechFieldLimits.SingleRowId}, 0, {First}, 'supertonic:Z9')"));

        exception.SqlState.ShouldBe(CheckViolation);
        exception.ConstraintName.ShouldBe("ck_speech_setting_reply_voice");
    }

    [Test]
    public async Task The_database_refuses_a_recognition_model_outside_the_list()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO speech_setting (id, engine, updated_utc, recognition_model) VALUES ({SpeechFieldLimits.SingleRowId}, 0, {First}, 'whisper-1')"));

        exception.SqlState.ShouldBe(CheckViolation);
        exception.ConstraintName.ShouldBe("ck_speech_setting_recognition_model");
    }

    [Test]
    public async Task A_recognition_model_is_stored_and_kept_by_a_save_that_does_not_name_one()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SpeechSettingsRepository<TestDbContext>(context);
            await repository.SaveAsync(SpeechEngine.LocalStt, null, null, null, null, SpeechModelIds.Ribbon, First, CancellationToken.None);
            await repository.SaveAsync(SpeechEngine.LocalStt, null, null, null, null, null, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await new SpeechSettingsRepository<TestDbContext>(check).FindAsync(CancellationToken.None))!.RecognitionModel.ShouldBe(SpeechModelIds.Ribbon);
    }

    [Test]
    public async Task A_second_save_replaces_every_value_and_leaves_one_row()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, true, DefaultVoice, null, null, null, First, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.None, false, OtherVoice, null, null, null, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var rows = await check.Set<SpeechSetting>().AsNoTracking().ToListAsync();
        rows.Count.ShouldBe(1);
        rows[0].Engine.ShouldBe(SpeechEngine.None);
        rows[0].SpokenReplies.ShouldBe(false);
        rows[0].ReplyVoice.ShouldBe(OtherVoice);
        rows[0].UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task A_first_save_with_the_engine_alone_leaves_the_switch_and_the_voice_unset()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.None, null, null, null, null, null, First, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await new SpeechSettingsRepository<TestDbContext>(check).FindAsync(CancellationToken.None);
        found.ShouldNotBeNull();
        found.Engine.ShouldBe(SpeechEngine.None);
        found.SpokenReplies.ShouldBeNull();
        found.ReplyVoice.ShouldBeNull();
    }

    [Test]
    public async Task A_save_with_the_engine_alone_keeps_the_stored_switch_and_voice()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, false, OtherVoice, null, null, null, First, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.None, null, null, null, null, null, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await new SpeechSettingsRepository<TestDbContext>(check).FindAsync(CancellationToken.None);
        found.ShouldNotBeNull();
        found.Engine.ShouldBe(SpeechEngine.None);
        found.SpokenReplies.ShouldBe(false);
        found.ReplyVoice.ShouldBe(OtherVoice);
        found.UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task A_save_with_only_the_voice_keeps_an_unset_switch_unset()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, null, null, null, null, null, First, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new SpeechSettingsRepository<TestDbContext>(context).SaveAsync(SpeechEngine.LocalStt, null, OtherVoice, null, null, null, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await new SpeechSettingsRepository<TestDbContext>(check).FindAsync(CancellationToken.None);
        found.ShouldNotBeNull();
        found.SpokenReplies.ShouldBeNull();
        found.ReplyVoice.ShouldBe(OtherVoice);
    }

    [Test]
    public async Task Two_simultaneous_first_saves_both_finish_and_leave_one_row_holding_one_of_the_two_inputs()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using var firstContext = TestDatabase.CreateContext();
            await using var secondContext = TestDatabase.CreateContext();

            await Task.WhenAll(
                new SpeechSettingsRepository<TestDbContext>(firstContext).SaveAsync(SpeechEngine.LocalStt, true, DefaultVoice, null, null, SpeechModelIds.Ribbon, First, CancellationToken.None),
                new SpeechSettingsRepository<TestDbContext>(secondContext).SaveAsync(SpeechEngine.None, true, DefaultVoice, null, null, SpeechModelIds.Recognition, Second, CancellationToken.None));

            await using var check = TestDatabase.CreateContext();
            var rows = await check.Set<SpeechSetting>().AsNoTracking().ToListAsync();
            rows.Count.ShouldBe(1);
            var stored = (rows[0].Engine, rows[0].RecognitionModel, rows[0].UpdatedUtc);
            stored.ShouldBeOneOf((SpeechEngine.LocalStt, SpeechModelIds.Ribbon, First), (SpeechEngine.None, SpeechModelIds.Recognition, Second));
        }
    }

    [Test]
    public async Task The_database_refuses_a_settings_row_with_another_id()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO speech_setting (id, engine, updated_utc) VALUES ({SecondRowId}, 0, {First})"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_speech_writes_keep_engine_and_the_other_value()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SpeechSettingsRepository<TestDbContext>(context);
            await repository.SaveAsync(SpeechEngine.None, true, OtherVoice, null, null, null, First, CancellationToken.None);
            (await repository.UpdateSpokenRepliesAsync(false, Second, CancellationToken.None)).ShouldBeTrue();
            (await repository.UpdateReplyVoiceAsync("supertonic:F2", Second, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.Set<SpeechSetting>().AsNoTracking().SingleAsync();
        row.Engine.ShouldBe(SpeechEngine.None);
        row.SpokenReplies.ShouldBe(false);
        row.ReplyVoice.ShouldBe("supertonic:F2");
        row.UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task The_speech_writes_without_a_row_write_nothing()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SpeechSettingsRepository<TestDbContext>(context);
            (await repository.UpdateSpokenRepliesAsync(false, Second, CancellationToken.None)).ShouldBeFalse();
            (await repository.UpdateReplyVoiceAsync(OtherVoice, Second, CancellationToken.None)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.Set<SpeechSetting>().AsNoTracking().CountAsync()).ShouldBe(0);
    }
}
