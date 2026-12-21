// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Speech;

/// <summary>
/// Maps <see cref="SpeechSetting"/> to <c>speech_setting</c> and <see cref="SpeechGlossaryEntry"/> to <c>speech_glossary_entry</c> with
/// the names and checks the Klacks apps already use. No foreign key and no index.
/// </summary>
internal static class SpeechModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SpeechSetting>(entity =>
        {
            entity.ToTable(SpeechTables.Setting, table =>
            {
                table.HasCheckConstraint(SpeechTables.SingleRowName, SpeechTables.SingleRow);
                table.HasCheckConstraint(SpeechTables.ReplyVoiceName, SpeechTables.ReplyVoice);
                table.HasCheckConstraint(SpeechTables.RecognitionModelName, SpeechTables.RecognitionModel);
            });
            entity.Property(setting => setting.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<SpeechGlossaryEntry>(entity =>
        {
            entity.ToTable(SpeechTables.GlossaryEntry);
            entity.Property(entry => entry.Id).ValueGeneratedNever();
        });
    }
}
