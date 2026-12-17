// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Adds the library's tables to the app's model. The app calls it in <c>OnModelCreating</c>, keeps its own migrations and adds its own
/// foreign keys (for example from <c>owner_preference.owner_id</c> to its owner table). The names assume Npgsql with snake_case naming.
/// </summary>
public static class KlacksCommonModelBuilderExtensions
{
    public static ModelBuilder ApplyKlacksCommonConfigurations(this ModelBuilder modelBuilder)
    {
        OwnerPreferenceModelConfiguration.Apply(modelBuilder);
        SpeechModelConfiguration.Apply(modelBuilder);
        LlmModelConfiguration.Apply(modelBuilder);
        return modelBuilder;
    }
}
